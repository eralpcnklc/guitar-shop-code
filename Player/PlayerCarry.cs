using System;
using System.Collections.Generic;
using GuitarShop.Items;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Player
{
    /// <summary>
    /// Oyuncunun eli. Ortak tutma mantığı (eldeki nesne, kayıt, ayrılınca bırakma) ItemHolder'da;
    /// burada sadece oyuncuya özel kısımlar var: istek gönderme, ret mesajları, bırakma noktası hesabı.
    /// Host'ta tutulan veri: HeldItem referansı (sadece host yazar).
    /// Senkronlanan: sadece "kimin elinde ne var" - eldeki nesnenin pozisyonu GÖNDERİLMEZ.
    /// Bırakma: client isteği atar, bırakma noktasını host hesaplar.
    /// </summary>
    public class PlayerCarry : ItemHolder
    {
        // clientId -> PlayerCarry. RPC'yi gönderen oyuncuyu bulmak için (host ve client'ta).
        private static readonly Dictionary<ulong, PlayerCarry> s_ByClientId = new Dictionary<ulong, PlayerCarry>();

        public static PlayerCarry Local { get; private set; }

        public static bool TryGet(ulong clientId, out PlayerCarry carry) => s_ByClientId.TryGetValue(clientId, out carry);

        [Header("Bağlantı noktaları")]
        [Tooltip("Göz hizası (CameraPivot). Host'ta mesafe kontrolü ve bırakma noktası için kullanılır.")]
        [SerializeField] private Transform eyePoint;
        [Tooltip("Yerel oyuncuda eldeki nesnenin görüneceği yer (kameranın çocuğu).")]
        [SerializeField] private Transform firstPersonHoldAnchor;
        [Tooltip("Diğer oyuncuların ekranında eldeki nesnenin görüneceği yer (göğüs önü). SİLME.")]
        [SerializeField] private Transform thirdPersonHoldAnchor;
        [Tooltip("Karakter modelinin tutma noktaları. Diğer oyuncuların ekranında müşteriyle aynı NPC tutuş kuralı " +
                 "(gitar sapından sağ elde, küçük ürün avuçta, kutu göğüs önünde). Boşsa TPHoldAnchor kullanılır.")]
        [SerializeField] private HumanoidHoldRig rig;

        [Header("Bırakma (host'ta hesaplanır)")]
        [SerializeField] private float dropDistance = 1.2f;
        [Tooltip("Client'ın bildirdiği kamera pozisyonu, host'taki göz pozisyonundan en fazla bu kadar sapabilir.")]
        [SerializeField] private float maxEyeOffset = 1.5f;
        [SerializeField] private LayerMask dropObstacleMask = ~0;

        [Tooltip("İstek cevapsız kalırsa (paket kaybı vb.) bu süre sonra tekrar denemeye izin verilir.")]
        [SerializeField] private float requestTimeout = 0.75f;

        private float _pendingUntil;

        /// <summary>Yerel oyuncuya geri bildirim (örn. "Başkası aldı").</summary>
        public event Action<string> Feedback;

        public bool IsRequestPending => Time.time < _pendingUntil;

        public Vector3 EyePosition => eyePoint != null ? eyePoint.position : transform.position + Vector3.up * 1.6f;

        public override Vector3 ReachOrigin => EyePosition;

        /// <summary>Yerel oyuncuda kameraya, diğerlerinde gövdeye bağlı tutma noktası.</summary>
        public override Transform HoldAnchor => IsOwner ? firstPersonHoldAnchor : thirdPersonHoldAnchor;

        public override bool IsFirstPersonView => IsOwner;

        /// <summary>
        /// SADECE YEREL GÖRSEL: yerel oyuncuda false (birinci şahıs tutuşu aynen kalır: FPHoldAnchor + ürünün FP pozu).
        /// Diğer oyuncuların ekranında karakterin el / göğüs kemiğine NPC tutuş kuralıyla bağlanır.
        /// </summary>
        public override bool TryGetHoldPose(PickupItem item, out Transform anchor, out Vector3 offset,
                                            out Quaternion rotation)
        {
            if (!IsOwner && rig != null) return rig.TryGetHoldPose(item, out anchor, out offset, out rotation);
            return base.TryGetHoldPose(item, out anchor, out offset, out rotation);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            s_ByClientId[OwnerClientId] = this;
            if (IsOwner) Local = this;
        }

        public override void OnNetworkDespawn()
        {
            // Taban sınıf: host'ta elindekini önüne bırakır, kaydı siler.
            base.OnNetworkDespawn();

            if (s_ByClientId.TryGetValue(OwnerClientId, out var registered) && registered == this)
            {
                s_ByClientId.Remove(OwnerClientId);
            }
            if (Local == this) Local = null;
        }

        // Host cevap verdi; bekleyen istek bitti.
        protected override void OnHeldItemChanged() => _pendingUntil = 0f;

        protected override void GetDropPose(PickupItem item, out Vector3 position, out Quaternion rotation)
        {
            position = ComputeDropPosition(EyePosition, transform.forward, item);
            rotation = FlatRotation(transform.forward);
        }

        // ---------- Yerel oyuncu tarafı ----------

        /// <summary>Bir istek gönderildi; cevap gelene kadar yeni istek atılmasın.</summary>
        public void MarkRequestPending() => _pendingUntil = Time.time + requestTimeout;

        /// <summary>Host cevap verdi (ör. elimizdeki kutunun içeriği değişti); yeni istek atılabilir.</summary>
        public void ClearPending() => _pendingUntil = 0f;

        /// <summary>Host isteği reddetti (sadece yerel oyuncuda çağrılır).</summary>
        public void NotifyRejected(string reason)
        {
            _pendingUntil = 0f;
            Feedback?.Invoke(reason);
        }

        /// <summary>Host'ta çağrılır: ret sebebini sadece bu oyuncuya gönderir.</summary>
        public override void ServerNotify(string reason)
        {
            if (!IsServer || !IsSpawned || string.IsNullOrEmpty(reason)) return;
            NotifyRejectedRpc(reason);
        }

        [Rpc(SendTo.Owner)]
        private void NotifyRejectedRpc(string reason) => NotifyRejected(reason);

        public void RequestDrop(Transform viewCamera)
        {
            if (!IsOwner || !IsHolding || IsRequestPending) return;
            MarkRequestPending();
            RequestDropRpc(viewCamera.position, viewCamera.forward);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestDropRpc(Vector3 viewPosition, Vector3 viewForward)
        {
            PickupItem item = HeldItem;
            if (item == null) return;

            // Client'tan gelen değerlere körü körüne güvenme: göz pozisyonuna yakın olmalı.
            Vector3 eye = EyePosition;
            if (!IsFinite(viewPosition) || (viewPosition - eye).sqrMagnitude > maxEyeOffset * maxEyeOffset)
            {
                Debug.LogWarning($"Client {OwnerClientId} sent invalid eye position {viewPosition}, using {eye} instead.");
                viewPosition = eye;
            }
            if (!IsFinite(viewForward) || viewForward.sqrMagnitude < 0.01f)
            {
                viewForward = transform.forward;
            }
            viewForward.Normalize();

            item.ServerDrop(ComputeDropPosition(viewPosition, viewForward, item), FlatRotation(viewForward));
        }

        // ---------- Host tarafı ----------

        private Vector3 ComputeDropPosition(Vector3 origin, Vector3 direction, PickupItem item)
        {
            float radius = Mathf.Max(0.05f, item.DropRadius);
            float distance = dropDistance;

            // Duvara / yere gömülmesin: önündeki ilk engelin hemen önünde dur.
            if (Physics.SphereCast(origin, radius, direction, out RaycastHit hit, dropDistance,
                                   dropObstacleMask, QueryTriggerInteraction.Ignore))
            {
                distance = Mathf.Max(0f, hit.distance - 0.02f);
            }

            return origin + direction * distance;
        }

        private static Quaternion FlatRotation(Vector3 forward)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
        }

        private static bool IsFinite(Vector3 v) =>
            float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
