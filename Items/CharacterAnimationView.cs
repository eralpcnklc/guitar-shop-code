using UnityEngine;

namespace GuitarShop.Items
{
    /// <summary>
    /// SADECE YEREL: Humanoid karakterin (müşteri, oyuncu) animasyonu. NetworkAnimator kullanılmaz.
    /// - Yürüme hızı her bilgisayarda kendi gördüğü pozisyon değişiminden hesaplanır (NavMeshAgent,
    ///   CharacterController ya da NetworkTransform hareket ettirir; hepsinde aynı yol çalışır) ve "Speed"e yazılır.
    /// - Hız Walk klibinin hızını geçerse (oyuncu klipten hızlı yürür) Animator hızı orantılı artırılır, ayak kaymaz.
    /// - Elde iki kolla taşınan bir şey (TwoHanded) varsa kol katmanının ("Carry") ağırlığı yumuşakça 1'e, yoksa 0'a gider.
    ///   "Kim neyi tutuyor" zaten senkron olduğu için ek ağ verisi gerekmez.
    /// </summary>
    public class CharacterAnimationView : MonoBehaviour
    {
        [Tooltip("Visual altındaki karakter modelinin Animator'ı. SİLME.")]
        [SerializeField] private Animator animator;
        [SerializeField] private string speedParameter = "Speed";
        [Tooltip("Hız yumuşatma (büyük = daha hızlı tepki).")]
        [SerializeField, Min(0.1f)] private float smoothing = 10f;

        [Header("Klipten hızlı yürüme")]
        [Tooltip("Walk klibinin kendi ilerleme hızı (m/sn) = blend tree'deki Walk eşiği.")]
        [SerializeField, Min(0.1f)] private float walkAnimSpeed = 1.4f;
        [Tooltip("Hız Walk klibini geçince Animator en fazla bu kat hızlanır. 1 = kapalı.")]
        [SerializeField, Min(1f)] private float maxPlaybackSpeed = 1f;

        [Header("Kol katmanı (iki kolla taşıma)")]
        [Tooltip("Animator Controller'daki kol katmanının adı.")]
        [SerializeField] private string carryLayerName = "Carry";
        [Tooltip("Katman ağırlığının 0↔1 geçiş süresi (saniye).")]
        [SerializeField, Min(0.01f)] private float carryBlendTime = 0.25f;

        [Tooltip("Boşsa aynı objede aranır.")]
        [SerializeField] private ItemHolder holder;

        private Vector3 _lastPosition;
        private int _speedHash;
        private bool _hasParameter;
        private int _carryLayer = -1;
        private float _carryWeight;

        /// <summary>Yatay yürüme hızı (m/sn), yumuşatılmış. Her bilgisayarda yerel.</summary>
        public float Speed { get; private set; }

        private void Awake()
        {
            _lastPosition = transform.position;
            _speedHash = Animator.StringToHash(speedParameter);
            if (holder == null) holder = GetComponent<ItemHolder>();

            if (animator != null)
            {
                foreach (AnimatorControllerParameter p in animator.parameters)
                {
                    if (p.nameHash == _speedHash && p.type == AnimatorControllerParameterType.Float) _hasParameter = true;
                }
                _carryLayer = animator.GetLayerIndex(carryLayerName);
                if (_carryLayer >= 0) animator.SetLayerWeight(_carryLayer, 0f);
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || animator == null) return;

            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;

            // Işınlanma (spawn, düzeltme) koşu gibi görünmesin.
            float raw = delta.magnitude / dt;
            if (raw > 20f) raw = 0f;

            Speed = Mathf.Lerp(Speed, raw, 1f - Mathf.Exp(-smoothing * dt));
            if (Speed < 0.01f) Speed = 0f;

            if (_hasParameter) animator.SetFloat(_speedHash, Speed);

            if (maxPlaybackSpeed > 1f)
            {
                animator.speed = Mathf.Clamp(Speed / walkAnimSpeed, 1f, maxPlaybackSpeed);
            }

            if (_carryLayer >= 0)
            {
                bool carrying = holder != null && holder.TryGetHeldHoldType(out NpcHoldType type) &&
                                type == NpcHoldType.TwoHanded;
                _carryWeight = Mathf.MoveTowards(_carryWeight, carrying ? 1f : 0f, dt / carryBlendTime);
                animator.SetLayerWeight(_carryLayer, _carryWeight);
            }
        }
    }
}
