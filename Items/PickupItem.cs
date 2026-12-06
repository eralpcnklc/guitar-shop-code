using GuitarShop.Interaction;
using GuitarShop.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// Alınıp taşınabilen nesne.
    ///
    /// Host'ta tutulan veri: HolderId (kimin elinde), Rigidbody fiziği, pozisyon.
    /// Senkronlanan: HolderId (NetworkVariable) + yerdeyken pozisyon (NetworkTransform, Server yetkili).
    /// Senkronlanmayan: eldeyken görünüm. Her peer "Visual" alt objesini kendi ekranında
    /// tutanın anchor'ına bağlı çizer.
    ///
    /// Tutan bir ItemHolder'dır (oyuncu ya da ileride NPC); HolderId onun NetworkObjectId'sidir.
    /// NGO sahipliği hep host'ta kalır; böylece NetworkTransform otoritesi hiç el değiştirmez
    /// ve herkes aynı pozisyonu görür.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    [RequireComponent(typeof(NetworkRigidbody))]
    public class PickupItem : NetworkBehaviour, IInteractable
    {
        public const ulong NoHolder = ItemHolder.NoHolder;

        [SerializeField] private string displayName = "Kutu";

        [Tooltip("Mesh'leri taşıyan alt obje. Collider İÇERMEMELİ. Eldeyken anchor'ı takip eder.")]
        [SerializeField] private Transform visual;

        [Header("Host kuralları")]
        [Tooltip("Host'ta: tutanın gözü ile nesne arasındaki en fazla mesafe.")]
        [SerializeField] private float maxPickupDistance = 3.5f;

        [Header("Uyuma (host)")]
        [SerializeField] private float settleLinearSpeed = 0.05f;
        [SerializeField] private float settleAngularSpeed = 0.1f;
        [SerializeField] private float settleTime = 0.4f;

        [Header("Bırakma görseli (client)")]
        [Tooltip("Bırakınca yeni pozisyon bu süre içinde gelmezse görsel yine de yerine oturur.")]
        [SerializeField] private float releaseVisualTimeout = 0.3f;

      
        private Transform leftHandGrip;
        private Transform rightHandGrip;

        private readonly NetworkVariable<ulong> _holderId = new NetworkVariable<ulong>(
            NoHolder, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Rigidbody _rb;
        private NetworkTransform _networkTransform;
        private NetworkRigidbody _networkRigidbody;
        private Collider[] _colliders;

        private Vector3 _visualLocalPos;
        private Quaternion _visualLocalRot;
        private Vector3 _visualLocalScale = Vector3.one;

        // Host: son uyumadan sonra hareket etti mi? (Uyuyunca son pozisyonu bir kez kesin olarak yollamak için.)
        private bool _serverAwakeSinceLastSettle;
        private float _serverStillTimer;

        // Client: bırakıldı ama yeni kök pozisyonu henüz gelmemiş olabilir.
        private bool _releasePending;
        private float _releaseDeadline;
        private Vector3 _rootPositionWhileHeld;

        /// <summary>Tutanın NetworkObjectId'si; kimse tutmuyorsa NoHolder.</summary>
        public ulong HolderId => _holderId.Value;
        public bool IsHeld => _holderId.Value != NoHolder;
        
        public Transform LeftHandGrip => leftHandGrip;
        public Transform RightHandGrip => rightHandGrip;

        public bool HasHandGrips => leftHandGrip != null && rightHandGrip != null;

        /// <summary>Tutan (oyuncu / NPC); kimse tutmuyorsa veya bu bilgisayarda bulunamıyorsa null.</summary>
        public ItemHolder Holder => ItemHolder.TryGet(_holderId.Value, out var holder) ? holder : null;

        /// <summary>İpuçlarında görünen ad. Türeyen sınıflar içeriğe göre değiştirebilir.</summary>
        public virtual string DisplayName => displayName;

        /// <summary>Host'un bırakma noktasını hesaplarken kullandığı yaklaşık yarıçap.</summary>
        public float DropRadius { get; private set; } = 0.25f;

        protected Transform Visual => visual;

        protected virtual void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _networkTransform = GetComponent<NetworkTransform>();
            _networkRigidbody = GetComponent<NetworkRigidbody>();
            _colliders = GetComponentsInChildren<Collider>(true);
            

            if (visual == null)
            {
                Debug.LogError($"[{nameof(PickupItem)}] '{name}' için Visual alt objesi atanmamış.", this);
            }
            else
            {
                _visualLocalPos = visual.localPosition;
                _visualLocalRot = visual.localRotation;
                _visualLocalScale = visual.localScale;
            }

            RecomputeDropRadius();
            RefreshHandGripPoints();
        }

        public override void OnNetworkSpawn()
        {
            _holderId.OnValueChanged += HandleHolderChanged;
            // Geç katılan client da mevcut durumu aynı yoldan uygular.
            ApplyHeldState(_holderId.Value, instantVisual: true);
            _serverAwakeSinceLastSettle = true;
        }

        public override void OnNetworkDespawn()
        {
            _holderId.OnValueChanged -= HandleHolderChanged;

            if (IsServer && IsHeld && ItemHolder.TryGet(_holderId.Value, out var holder))
            {
                holder.ServerSetHeldItem(null);
            }
        }

        // ---------- IInteractable (yerel oyuncu) ----------

        public virtual InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || !CanPickUp(interactor)) return InteractionOption.None;
            return InteractionOption.Available($"E ile al: {DisplayName}");
        }

        public virtual void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || !CanPickUp(interactor)) return;
            interactor.Carry.MarkRequestPending();
            RequestPickupRpc();
        }

        private bool CanPickUp(PlayerInteractor interactor) =>
            IsSpawned && !IsHeld && interactor.Carry != null &&
            !interactor.Carry.IsHolding && !interactor.Carry.IsRequestPending;

        // ---------- Host onaylı alma ----------

        [Rpc(SendTo.Server)]
        private void RequestPickupRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            if (!PlayerCarry.TryGet(senderId, out var carry) || !carry.IsSpawned) return;

            string rejectReason = ServerTryGiveTo(carry, checkDistance: true);
            if (rejectReason != null) carry.ServerNotify(rejectReason);
        }

        /// <summary>
        /// Sadece host. Nesneyi bir tutucuya (oyuncu / NPC) verir. RPC'ler host'ta tek tek, geliş sırasıyla
        /// işlenir; aynı nesne için iki istek gelirse ilki HolderId'yi doldurur, ikincisi "IsHeld" kontrolüne takılır.
        /// </summary>
        /// <param name="checkDistance">false: host kendisi oluşturup veriyor (ör. raftan alınan serbest ürün).</param>
        /// <returns>null = başarılı, aksi halde ret sebebi.</returns>
        public string ServerTryGiveTo(ItemHolder holder, bool checkDistance)
        {
            if (!IsServer || !IsSpawned) return "Nesne hazır değil";
            if (IsHeld) return "Bu nesne başkasının elinde";
            if (holder == null || !holder.IsSpawned) return "Tutan bulunamadı";
            if (holder.IsHolding) return "Elin zaten dolu";

            if (checkDistance)
            {
                float maxDistance = maxPickupDistance + DropRadius;
                if ((_rb.worldCenterOfMass - holder.ReachOrigin).sqrMagnitude > maxDistance * maxDistance)
                {
                    return "Çok uzak";
                }
            }

            // Fiziği durdur, sonra durumu yaz. OnValueChanged host'ta da hemen tetiklenir.
            ServerSetPhysicsActive(false);
            _holderId.Value = holder.HolderId;
            holder.ServerSetHeldItem(this);
            return null;
        }

        // ---------- Host'ta bırakma ----------

        /// <summary>Sadece host çağırır. Pozisyonu host belirler ve Teleport ile herkese tek seferde yollar.</summary>
        public void ServerDrop(Vector3 position, Quaternion rotation)
        {
            if (!IsServer || !IsHeld) return;

            if (ItemHolder.TryGet(_holderId.Value, out var holder))
            {
                holder.ServerSetHeldItem(null);
            }

            // Kinematikken ışınla (interpolasyon yok, tüm client'larda aynı nokta).
            _rb.position = position;
            _rb.rotation = rotation;
            _networkTransform.Teleport(position, rotation, transform.localScale);

            _holderId.Value = NoHolder;
            ServerSetPhysicsActive(true);
        }

        /// <summary>Sadece host: tutanın elinden çıkar ve nesneyi yok et (ör. ürün yuvaya kondu).</summary>
        public void ServerDespawnFromHand()
        {
            if (!IsServer || !IsSpawned) return;

            if (ItemHolder.TryGet(_holderId.Value, out var holder))
            {
                holder.ServerSetHeldItem(null);
            }
            _holderId.Value = NoHolder;
            NetworkObject.Despawn(destroy: true);
        }

        private void ServerSetPhysicsActive(bool active)
        {
            if (!active && !_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            _networkRigidbody.SetIsKinematic(!active);

            if (active)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.WakeUp();
                _serverAwakeSinceLastSettle = true;
                _serverStillTimer = 0f;
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;

            if (IsHeld)
            {
                // Güvenlik ağı: tutan bir şekilde yok olduysa nesne kilitli kalmasın.
                if (!ItemHolder.TryGet(_holderId.Value, out _))
                {
                    _holderId.Value = NoHolder;
                    ServerSetPhysicsActive(true);
                }
                return;
            }

            if (_rb.isKinematic) return;

            if (_rb.IsSleeping())
            {
                if (_serverAwakeSinceLastSettle) ServerFinalizeSettle();
                return;
            }

            _serverAwakeSinceLastSettle = true;

            bool still = _rb.linearVelocity.sqrMagnitude < settleLinearSpeed * settleLinearSpeed &&
                         _rb.angularVelocity.sqrMagnitude < settleAngularSpeed * settleAngularSpeed;

            _serverStillTimer = still ? _serverStillTimer + Time.fixedDeltaTime : 0f;

            if (_serverStillTimer >= settleTime)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.Sleep();
                ServerFinalizeSettle();
            }
        }

        /// <summary>
        /// Nesne uyudu: son kesin pozisyonu bir kez Teleport ile yolla. NetworkTransform eşiklerinin
        /// altında kalan son küçük hareketler yüzünden client'ta milimetrik / derecelik fark kalmaz.
        /// Bundan sonra değişim olmadığı için senkron trafiği durur.
        /// </summary>
        private void ServerFinalizeSettle()
        {
            _serverAwakeSinceLastSettle = false;
            _serverStillTimer = 0f;
            _networkTransform.Teleport(transform.position, transform.rotation, transform.localScale);
        }

        // ---------- Herkeste: durumdan görünüm türet ----------

        private void HandleHolderChanged(ulong previous, ulong current) => ApplyHeldState(current, instantVisual: false);

        private void ApplyHeldState(ulong holderId, bool instantVisual)
        {
            bool held = holderId != NoHolder;

            // Eldeyken kimse raycast ile vuramasın, fizikte çarpışmasın.
            foreach (var col in _colliders)
            {
                if (col != null) col.enabled = !held;
            }

            if (held)
            {
                _releasePending = false;
                _rootPositionWhileHeld = transform.position;
                return;
            }

            if (instantVisual || IsServer)
            {
                // Host'ta Teleport zaten bu karede uygulandı.
                ResetVisual();
            }
            else
            {
                // Client: HolderId ile yeni pozisyon farklı mesajlarda gelebilir.
                // Kök pozisyon değişene (veya zaman aşımına) kadar görseli elde bırak; titreme olmasın.
                _releasePending = true;
                _releaseDeadline = Time.time + releaseVisualTimeout;
            }
        }

        /// <summary>
        /// Elde tutuş: anchor'a göre ofset, rotasyon ve ölçek. Varsayılan etkisiz (kutular).
        /// Her karede çağrılır; türeyen sınıf değeri canlı veriden (ör. ProductData) okuyabilir.
        /// </summary>
        protected virtual void GetHoldPose(bool firstPerson, out Vector3 offset, out Quaternion rotation, out float scale)
        {
            offset = Vector3.zero;
            rotation = Quaternion.identity;
            scale = 1f;
        }

        /// <summary>
        /// Karakterin (müşteri, diğer oyuncular) elinde tutuş: tip ve bağlantı noktasına göre ofset (metre).
        /// Varsayılan: iki kolla göğüs önünde, ofsetsiz. Her karede çağrılır.
        /// </summary>
        public virtual void GetNpcHoldPose(out NpcHoldType type, out Vector3 offset, out Quaternion rotation)
        {
            type = NpcHoldType.TwoHanded;
            offset = Vector3.zero;
            rotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            if (visual == null || !IsSpawned) return;

            if (IsHeld)
            {
                ItemHolder holder = Holder;
                if (holder != null &&
                    holder.TryGetHoldPose(this, out Transform customAnchor, out Vector3 customOffset, out Quaternion customRotation) &&
                    customAnchor != null)
                {
                    // Tutucu pozu kendisi belirliyor (ör. müşterinin el kemiği). Ofset metre cinsinden:
                    // kemiğin ölçeği (Mixamo armature'ı ölçekli olabilir) hesaba katılmaz. Ölçek değişmez.
                    Quaternion anchorRotation = customAnchor.rotation;
                    visual.SetPositionAndRotation(customAnchor.position + anchorRotation * customOffset,
                                                  anchorRotation * customRotation);
                    visual.localScale = _visualLocalScale;
                }
                else if (holder != null && holder.HoldAnchor != null)
                {
                    Transform anchor = holder.HoldAnchor;
                    GetHoldPose(holder.IsFirstPersonView, out Vector3 offset, out Quaternion rotation, out float scale);
                    visual.SetPositionAndRotation(anchor.TransformPoint(offset), anchor.rotation * rotation);
                    visual.localScale = _visualLocalScale * scale;
                }
                return;
            }

            if (_releasePending)
            {
                bool rootMoved = (transform.position - _rootPositionWhileHeld).sqrMagnitude > 0.0001f;
                if (rootMoved || Time.time >= _releaseDeadline)
                {
                    _releasePending = false;
                    ResetVisual();
                }
            }
        }

        private void ResetVisual()
        {
            if (visual == null) return;
            visual.localPosition = _visualLocalPos;
            visual.localRotation = _visualLocalRot;
            visual.localScale = _visualLocalScale;
        }

        /// <summary>Collider boyutu değişince (ör. serbest ürünün şekli kurulunca) çağrılır.</summary>
        public void RecomputeDropRadius()
        {
            float radius = 0f;
            foreach (var col in _colliders)
            {
                if (col == null) continue;
                Vector3 extents = col is BoxCollider box
                    ? Vector3.Scale(box.size * 0.5f, col.transform.lossyScale)
                    : col.bounds.extents;
                radius = Mathf.Max(radius, extents.magnitude);
            }
            if (radius > 0f) DropRadius = Mathf.Min(radius, 0.5f);
        }
        public void RefreshHandGripPoints()
        {
            HandGripPoints gripPoints = GetComponentInChildren<HandGripPoints>();
            if (gripPoints != null)
            {
                leftHandGrip = gripPoints.LeftGripPoint;
                rightHandGrip = gripPoints.RightGripPoint;
            }
            else
            {
                leftHandGrip = null;
                rightHandGrip = null;
            }
        }
    }
}
