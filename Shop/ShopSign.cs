using System;
using GuitarShop.Interaction;
using GuitarShop.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace GuitarShop.Shop
{
    /// <summary>
    /// Kapıdaki "Açık / Kapalı" tabelası. Herhangi bir oyuncu E ile değiştirebilir.
    ///
    /// Host'ta tutulan ve senkronlanan: açık mı (NetworkVariable, sadece host yazar). Geç katılan spawn verisiyle alır.
    /// Client E'ye basınca RPC ile istek atar; host mesafeyi ve bekleme süresini kontrol edip değiştirir.
    /// Senkronlanmayan: tabelanın görünümü (yazı ve renk durumdan yerelde türetilir).
    /// Kapalıyken yeni müşteri gelmez (CustomerDirector okur); içerdekiler işini bitirir.
    /// </summary>
    public class ShopSign : NetworkBehaviour, IInteractable
    {
        public static ShopSign Instance { get; private set; }

        [Tooltip("Host oyunu açtığında dükkan açık mı başlasın?")]
        [SerializeField] private bool startOpen;

        [Header("Görünüm (yerel) — kod bu objeleri kullanır, SİLME")]
        [Tooltip("Durum yazıları (ön ve arka yüz).")]
        [SerializeField] private TMP_Text[] labels;
        [Tooltip("İsteğe bağlı: rengi duruma göre değişen tabela yüzeyi (Visual altında).")]
        [SerializeField] private Renderer boardRenderer;
        [SerializeField] private Color openTextColor = new Color(0.35f, 0.95f, 0.45f);
        [SerializeField] private Color closedTextColor = new Color(1f, 0.4f, 0.35f);
        [SerializeField] private Color openBoardColor = new Color(0.12f, 0.25f, 0.14f);
        [SerializeField] private Color closedBoardColor = new Color(0.28f, 0.1f, 0.09f);

        [Header("Host kuralları")]
        [SerializeField] private float maxUseDistance = 3.5f;
        [Tooltip("İki değişiklik arasındaki en kısa süre (iki oyuncu aynı anda basarsa titremesin).")]
        [SerializeField, Min(0f)] private float toggleCooldown = 0.4f;

        private readonly NetworkVariable<bool> _isOpen = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Collider _collider;
        private float _lastToggleTime = -100f;
        private MaterialPropertyBlock _block;

        /// <summary>Dükkan açık mı? Spawn olmadıysa kapalı sayılır.</summary>
        public bool IsOpen => IsSpawned && _isOpen.Value;

        /// <summary>Açık / kapalı değişti (herkeste). Spawn anında da bir kez tetiklenir.</summary>
        public event Action<bool> OpenChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(ShopSign)}] Sahnede birden fazla tabela var.", this);
                return;
            }
            Instance = this;
            _collider = GetComponentInChildren<Collider>();
            Refresh();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            // "Reload Scene" kapalıyken sahne objesi önceki oturumdan kalır; host başlangıç değerini yeniden yazar.
            if (IsServer) _isOpen.Value = startOpen;

            _isOpen.OnValueChanged += HandleChanged;
            Refresh();
            OpenChanged?.Invoke(IsOpen);
        }

        public override void OnNetworkDespawn()
        {
            _isOpen.OnValueChanged -= HandleChanged;
            Refresh();
        }

        private void HandleChanged(bool previous, bool current)
        {
            Refresh();
            OpenChanged?.Invoke(current);
        }

        private void Refresh()
        {
            bool open = IsOpen;
            if (labels != null)
            {
                foreach (TMP_Text label in labels)
                {
                    if (label == null) continue;
                    label.text = open ? "AÇIK" : "KAPALI";
                    label.color = open ? openTextColor : closedTextColor;
                }
            }

            if (boardRenderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                boardRenderer.GetPropertyBlock(_block);
                Color color = open ? openBoardColor : closedBoardColor;
                _block.SetColor("_BaseColor", color);
                _block.SetColor("_Color", color);
                boardRenderer.SetPropertyBlock(_block);
            }
        }

        // ---------- IInteractable (yerel oyuncu) ----------

        public InteractionOption GetOption(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary) return InteractionOption.None;
            if (!IsSpawned) return InteractionOption.Blocked("Tabela hazır değil");
            return InteractionOption.Available(_isOpen.Value ? "E ile dükkanı KAPAT" : "E ile dükkanı AÇ");
        }

        public void Interact(PlayerInteractor interactor, InteractionKind kind)
        {
            if (kind != InteractionKind.Primary || !IsSpawned) return;
            ToggleRpc();
        }

        // ---------- Host ----------

        [Rpc(SendTo.Server)]
        private void ToggleRpc(RpcParams rpcParams = default)
        {
            if (!PlayerCarry.TryGet(rpcParams.Receive.SenderClientId, out PlayerCarry carry) || !carry.IsSpawned) return;

            Vector3 eye = carry.EyePosition;
            Vector3 closest = _collider != null ? _collider.ClosestPoint(eye) : transform.position;
            if ((closest - eye).sqrMagnitude > maxUseDistance * maxUseDistance)
            {
                carry.ServerNotify("Çok uzak");
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastToggleTime < toggleCooldown) return; // aynı anda basan ikinci oyuncu: yok say
            _lastToggleTime = now;

            _isOpen.Value = !_isOpen.Value;
        }

        /// <summary>Sadece host (ileride kayıt sistemi / gün döngüsü kullanabilir).</summary>
        public void ServerSetOpen(bool open)
        {
            if (IsServer) _isOpen.Value = open;
        }
    }
}
