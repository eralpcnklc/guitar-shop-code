using System;
using System.Collections.Generic;
using GuitarShop.Items;
using GuitarShop.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using GuitarShop.Logic;

namespace GuitarShop.Customers
{
    /// <summary>
    /// Müşteri (NPC). Host'un kontrol ettiği NetworkObject.
    ///
    /// Host'ta tutulan ve senkronlanan: durum (NetworkVariable), kilitli fiyatın görüntüsü (NetworkVariable),
    /// pozisyon/dönüş (NetworkTransform, Server yetkili), eldeki ürün (CustomerHolder / ItemHolder).
    /// Sadece host'ta (senkronlanmaz): NavMeshAgent ve hedefleri, fiyat toleransı, sabır sayacı,
    /// bakılan / reddedilen ürünler, yuva rezervasyonu ve ÖDENECEK kilitli fiyat.
    /// Baş üstü mesajlar herkese tek seferlik RPC ile gider (geç katılan görmez, bilerek).
    ///
    /// Akış: yuva seç → yürü → bak → fiyat makulse al (fiyat kilitlenir) → kasa sırası → ödeme → çık.
    /// Pahalıysa "Çok pahalı!" → başka ürün. Ürün yoksa gezinip çıkar. Sırada sabrı biterse ürünü tezgaha bırakıp çıkar.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(CustomerHolder))]
    public class Customer : NetworkBehaviour
    {
        [Header("Hareket (host)")]
        [Tooltip("Hedefe bu kadar yaklaşınca varmış sayılır (metre).")]
        [SerializeField] private float arriveDistance = 0.3f;
        [Tooltip("Yuvanın önünde durma mesafesi (metre, yuvanın dışarı yönünde).")]
        [SerializeField] private float slotStandOff = 0.75f;
        [Tooltip("Bir hedefe bu süre içinde varamazsa vazgeçer (sıkışma koruması).")]
        [SerializeField] private float moveTimeout = 25f;
        [Tooltip("Dururken hedefe dönme hızı (derece/sn).")]
        [SerializeField] private float turnSpeed = 360f;

        private readonly NetworkVariable<CustomerState> _state = new NetworkVariable<CustomerState>(
            CustomerState.Entering, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Sadece GÖRÜNTÜ için (kasa paneli). Ödenen tutar host'taki _serverLockedPrice'tır.
        private readonly NetworkVariable<int> _lockedPriceDisplay = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NavMeshAgent _agent;
        private CustomerHolder _holder;

        // ---------- Sadece host ----------
        private CustomerConfig _config;
        private bool _configured;
        private int _serverLockedPrice;

        private SlotKey _targetSlot;
        private bool _hasTargetSlot;
        private int _targetProductId;
        private readonly HashSet<int> _rejectedProducts = new HashSet<int>();
        private readonly HashSet<SlotKey> _failedSlots = new HashSet<SlotKey>();
        private int _looks;

        private float _stateTimer;     // durumdaki geçen süre
        private float _moveTimer;      // şu anki hedefe yürüme süresi
        private float _browseEndTime;
        private float _nextRetryTime;
        private bool _patienceRunning;
        private float _patienceTimer;
        private Vector3 _destination;
        private bool _hasDestination;
        private Quaternion? _faceRotation;

        private ulong _registeredId = ulong.MaxValue;

        /// <summary>Baş üstü mesaj geldi (herkeste, yerel görsel için).</summary>
        public event Action<CustomerMessage> MessageShown;

        public CustomerState State => _state.Value;
        public CustomerHolder Holder => _holder;

        /// <summary>Elindeki ürün (herkeste okunabilir).</summary>
        public LooseProduct HeldProduct => _holder != null ? _holder.HeldItem as LooseProduct : null;

        /// <summary>Raftan aldığı andaki fiyat (görüntü). Kasa paneli gösterir.</summary>
        public int LockedPriceDisplay => _lockedPriceDisplay.Value;

        /// <summary>Sadece host: ödenecek tutar (raftan alındığı andaki fiyat).</summary>
        public int ServerLockedPrice => IsServer ? _serverLockedPrice : 0;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _holder = GetComponent<CustomerHolder>();
            // Hareketi sadece host yapar; client'ta agent hiç açılmaz (pozisyon NetworkTransform'dan gelir).
            _agent.enabled = false;
        }

        /// <summary>Sadece host, Spawn'dan ÖNCE çağrılır.</summary>
        public void ServerPrepare(CustomerConfig config)
        {
            _config = config;
            _configured = true;
        }

        public override void OnNetworkSpawn()
        {
            _registeredId = NetworkObjectId;
            if (!IsServer) return;

            if (!_configured)
            {
                Debug.LogWarning($"[{nameof(Customer)}] Ayarlar verilmeden spawn edildi; varsayılanlar kullanılıyor.", this);
                _config = new CustomerConfig
                {
                    WalkSpeed = 1.6f, PatienceSeconds = 45f, PriceTolerance = 0.15f,
                    InspectSeconds = 1.5f, MaxProductLooks = 3, BrowseSeconds = 12f,
                };
            }

            _agent.enabled = true;
            _agent.Warp(transform.position);
            _agent.speed = _config.WalkSpeed;
            SetState(CustomerState.Entering);
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;

            ReleaseTargetSlot();
            if (NetworkManager != null && !NetworkManager.ShutdownInProgress)
            {
                CheckoutCounter counter = CheckoutCounter.Instance;
                if (counter != null) counter.ServerRemoveId(_registeredId);
            }
            if (CustomerDirector.Instance != null) CustomerDirector.Instance.ServerUnregister(this);
            if (_agent != null) _agent.enabled = false;
            // Elinde ürün varsa CustomerHolder (ItemHolder) onu yere bırakır; ürün kaybolmaz.
        }

        // ================= Mesaj (herkes) =================

        [Rpc(SendTo.Everyone)]
        private void ShowMessageRpc(CustomerMessage message) => MessageShown?.Invoke(message);

        private void Say(CustomerMessage message)
        {
            if (IsServer && IsSpawned) ShowMessageRpc(message);
        }

        // ================= Host: durum makinesi =================

        private void Update()
        {
            if (!IsServer || !IsSpawned || !_agent.enabled) return;

            float dt = Time.deltaTime;
            _stateTimer += dt;
            if (_hasDestination) _moveTimer += dt;

            if (_patienceRunning)
            {
                _patienceTimer += dt;
                if (_patienceTimer >= _config.PatienceSeconds)
                {
                    AbandonPurchase();
                    return;
                }
            }

            switch (_state.Value)
            {
                case CustomerState.Entering: ChooseNextSlot(); break;
                case CustomerState.GoingToSlot: UpdateGoingToSlot(); break;
                case CustomerState.Inspecting: UpdateInspecting(); break;
                case CustomerState.Browsing: UpdateBrowsing(); break;
                case CustomerState.GoingToCheckout: UpdateGoingToCheckout(); break;
                case CustomerState.WaitingForQueue: UpdateWaitingForQueue(); break;
                case CustomerState.InQueue:
                case CustomerState.AtCounter: UpdateInQueue(); break;
                case CustomerState.Leaving: UpdateLeaving(); break;
            }

            UpdateFacing(dt);
        }

        private void SetState(CustomerState state)
        {
            _state.Value = state;
            _stateTimer = 0f;
        }

        // ---------- Ürün arama ----------

        private void ChooseNextSlot()
        {
            ReleaseTargetSlot();
            CustomerDirector director = CustomerDirector.Instance;

            if (_looks >= _config.MaxProductLooks)
            {
                StartLeaving();
                return;
            }

            if (director == null || !director.TryReserveSlot(_rejectedProducts, _failedSlots, out SlotKey key))
            {
                StartBrowsing();
                return;
            }

            if (!TryGetSlotStandPoint(key, out Vector3 standPoint))
            {
                director.ReleaseSlot(key);
                _failedSlots.Add(key);
                _nextRetryTime = Time.time; // hemen başka yuva dene (bir sonraki karede)
                return;
            }

            _targetSlot = key;
            _hasTargetSlot = true;
            _targetProductId = key.Content.ProductId;
            MoveTo(standPoint);
            SetState(CustomerState.GoingToSlot);
        }

        private bool TryGetSlotStandPoint(SlotKey key, out Vector3 point)
        {
            point = default;
            if (!key.IsValid) return false;

            Transform anchor = key.Slot.Anchor;
            Vector3 outward = anchor.forward;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = key.Furniture.transform.forward;
            outward.y = 0f;
            outward.Normalize();

            Vector3 target = anchor.position + outward * slotStandOff;
            target.y = key.Furniture.transform.position.y;
            if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) return false;
            point = hit.position;
            return true;
        }

        /// <summary>Hedeflenen yuvada hâlâ aynı ürün var mı? (Bir oyuncu almış olabilir.)</summary>
        private bool IsTargetStillAvailable()
        {
            if (!_hasTargetSlot || !_targetSlot.IsValid) return false;
            SlotContent content = _targetSlot.Content;
            return !content.IsEmpty && content.ProductId == _targetProductId;
        }

        private void UpdateGoingToSlot()
        {
            if (!IsTargetStillAvailable())
            {
                ChooseNextSlot(); // ürün alındı: başka ürüne bak
                return;
            }

            if (HasArrived())
            {
                FaceTowards(_targetSlot.Slot.Anchor.position);
                SetState(CustomerState.Inspecting);
            }
            else if (_moveTimer > moveTimeout || IsPathInvalid())
            {
                _failedSlots.Add(_targetSlot);
                ChooseNextSlot();
            }
        }

        private void UpdateInspecting()
        {
            if (!IsTargetStillAvailable())
            {
                ChooseNextSlot();
                return;
            }
            if (_stateTimer < _config.InspectSeconds) return;

            _looks++;
            ProductData product = _targetSlot.Furniture.GetProduct(_targetProductId);
            PriceBook book = PriceBook.Instance;
            if (product == null || book == null || !book.IsSpawned)
            {
                _failedSlots.Add(_targetSlot);
                ChooseNextSlot();
                return;
            }

            int price = book.GetPrice(product);
            if (!PriceRules.WillBuy(price, product.BasePrice, _config.PriceTolerance))
            {
                Say(CustomerMessage.TooExpensive);
                _rejectedProducts.Add(_targetProductId);
                ChooseNextSlot();
                return;
            }

            // Mevcut yol: yuva −1 ve elde serbest ürün aynı karede (toplam ürün sayısı değişmez).
            string error = _targetSlot.Furniture.ServerTakeLoose(_targetSlot.SlotIndex, _holder);
            if (error != null)
            {
                _failedSlots.Add(_targetSlot);
                ChooseNextSlot();
                return;
            }

            // Fiyat KİLİTLENİR: kasada bu tutar ödenir, etiket sonradan değişse de.
            _serverLockedPrice = price;
            _lockedPriceDisplay.Value = price;
            ReleaseTargetSlot();
            GoToCheckout();
        }

        private void StartBrowsing()
        {
            if (_state.Value != CustomerState.Browsing)
            {
                SetState(CustomerState.Browsing);
                _browseEndTime = Time.time + _config.BrowseSeconds;
                _nextRetryTime = Time.time + 2f;
                PickBrowseDestination();
            }
        }

        private void PickBrowseDestination()
        {
            CustomerDirector director = CustomerDirector.Instance;
            if (director != null && director.TryGetBrowsePoint(transform.position, out Vector3 point)) MoveTo(point);
            else Stop();
        }

        private void UpdateBrowsing()
        {
            if (Time.time >= _nextRetryTime)
            {
                _nextRetryTime = Time.time + 2f;
                // Bu arada rafa ürün kondu mu? (Önceden ulaşılamayan yuvalar tekrar denenebilir.)
                _failedSlots.Clear();
                CustomerDirector director = CustomerDirector.Instance;
                if (_looks < _config.MaxProductLooks && director != null && director.HasAnyCandidate(_rejectedProducts))
                {
                    ChooseNextSlot();
                    return;
                }
            }

            if (Time.time >= _browseEndTime)
            {
                // Pahalı bulduysa bunu zaten söyledi; hiç ürün bulamadıysa söylesin.
                if (_rejectedProducts.Count == 0) Say(CustomerMessage.NothingFound);
                StartLeaving();
                return;
            }

            if (!_hasDestination || HasArrived() || _moveTimer > moveTimeout) PickBrowseDestination();
        }

        // ---------- Kasa ----------

        private void GoToCheckout()
        {
            CheckoutCounter counter = CheckoutCounter.Instance;
            if (counter == null || !counter.IsSpawned)
            {
                // Kasa yok: ürünü önüne bırak (kaybolmasın) ve çık.
                DropHeldItemInFront();
                StartLeaving();
                return;
            }

            SetState(CustomerState.GoingToCheckout);
            if (counter.ServerTryJoinQueue(this))
            {
                SetState(CustomerState.InQueue);
            }
            else
            {
                MoveTo(SampleOrSelf(counter.OverflowPoint.position));
                SetState(CustomerState.WaitingForQueue);
            }
        }

        private void UpdateGoingToCheckout() => GoToCheckout();

        private void UpdateWaitingForQueue()
        {
            CheckoutCounter counter = CheckoutCounter.Instance;
            if (counter == null || !counter.IsSpawned)
            {
                GoToCheckout();
                return;
            }

            if (HasArrived())
            {
                _patienceRunning = true; // kasa bölgesine vardı: sabır sayacı başlar
                FaceRotation(counter.OverflowPoint.rotation);
            }

            if (Time.time >= _nextRetryTime)
            {
                _nextRetryTime = Time.time + 0.5f;
                if (counter.ServerTryJoinQueue(this)) SetState(CustomerState.InQueue);
            }
        }

        private void UpdateInQueue()
        {
            CheckoutCounter counter = CheckoutCounter.Instance;
            int index = counter != null ? counter.GetQueueIndex(this) : -1;
            if (index < 0)
            {
                // Sıradan düştü (ör. kasa kaldırıldı): tekrar dene.
                GoToCheckout();
                return;
            }

            Transform point = counter.GetQueuePoint(index);
            Vector3 target = SampleOrSelf(point.position);
            if (!_hasDestination || (target - _destination).sqrMagnitude > 0.01f) MoveTo(target);

            bool arrived = HasArrived();
            if (arrived)
            {
                _patienceRunning = true;
                FaceRotation(point.rotation);
            }

            CustomerState wanted = arrived && index == 0 ? CustomerState.AtCounter : CustomerState.InQueue;
            if (_state.Value != wanted) SetState(wanted);
        }

        /// <summary>Sadece host, CheckoutCounter çağırır: ödeme yapıldı (ürün yok edildi, para eklendi).</summary>
        public void ServerOnPaid()
        {
            if (!IsServer) return;
            _patienceRunning = false;
            _serverLockedPrice = 0;
            Say(CustomerMessage.Thanks);
            StartLeaving();
        }

        /// <summary>Sabır bitti: sıradan çık, ürünü tezgaha bırak (serbest ürün olarak kalır), dükkandan çık.</summary>
        private void AbandonPurchase()
        {
            _patienceRunning = false;
            Say(CustomerMessage.WaitedTooLong);

            CheckoutCounter counter = CheckoutCounter.Instance;
            if (counter != null) counter.ServerLeaveQueue(this);

            PickupItem item = _holder.HeldItem;
            if (item != null && item.IsSpawned)
            {
                if (counter != null)
                {
                    counter.ServerGetDropPose(out Vector3 position, out Quaternion rotation);
                    item.ServerDrop(position, rotation);
                }
                else DropHeldItemInFront();
            }

            _serverLockedPrice = 0;
            _lockedPriceDisplay.Value = 0;
            StartLeaving();
        }

        private void DropHeldItemInFront()
        {
            PickupItem item = _holder.HeldItem;
            if (item == null || !item.IsSpawned) return;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            item.ServerDrop(transform.position + forward.normalized * 0.45f + Vector3.up * 0.9f, Quaternion.LookRotation(forward));
        }

        // ---------- Çıkış ----------

        private void StartLeaving()
        {
            ReleaseTargetSlot();
            _patienceRunning = false;
            CustomerDirector director = CustomerDirector.Instance;
            Transform exit = director != null ? director.ExitPoint : null;
            if (exit == null)
            {
                NetworkObject.Despawn(destroy: true);
                return;
            }
            MoveTo(SampleOrSelf(exit.position));
            SetState(CustomerState.Leaving);
        }

        private void UpdateLeaving()
        {
            if (HasArrived() || _moveTimer > moveTimeout * 2f || IsPathInvalid())
            {
                // Elinde bir şey kaldıysa (olmamalı) ItemHolder despawn'da yere bırakır.
                NetworkObject.Despawn(destroy: true);
            }
        }

        // ================= Host: hareket yardımcıları =================

        private void MoveTo(Vector3 destination)
        {
            _destination = destination;
            _hasDestination = true;
            _moveTimer = 0f;
            _faceRotation = null;
            _agent.isStopped = false;
            _agent.SetDestination(destination);
        }

        private void Stop()
        {
            _hasDestination = false;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        private bool HasArrived()
        {
            if (!_hasDestination) return true;
            if (_agent.pathPending) return false;
            float threshold = Mathf.Max(arriveDistance, _agent.stoppingDistance);
            if (_agent.remainingDistance > threshold) return false;
            return !_agent.hasPath || _agent.velocity.sqrMagnitude < 0.05f || _agent.remainingDistance <= threshold * 0.5f;
        }

        private bool IsPathInvalid() => !_agent.pathPending && _agent.pathStatus == NavMeshPathStatus.PathInvalid;

        private Vector3 SampleOrSelf(Vector3 position) =>
            NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ? hit.position : position;

        private void FaceTowards(Vector3 worldPoint)
        {
            Vector3 direction = worldPoint - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) _faceRotation = Quaternion.LookRotation(direction.normalized);
        }

        private void FaceRotation(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) _faceRotation = Quaternion.LookRotation(forward.normalized);
        }

        private void UpdateFacing(float dt)
        {
            if (_faceRotation == null || _agent.velocity.sqrMagnitude > 0.05f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, _faceRotation.Value, turnSpeed * dt);
        }

        private void ReleaseTargetSlot()
        {
            if (!_hasTargetSlot) return;
            _hasTargetSlot = false;
            if (CustomerDirector.Instance != null) CustomerDirector.Instance.ReleaseSlot(_targetSlot);
            _targetSlot = default;
        }
    }
}
