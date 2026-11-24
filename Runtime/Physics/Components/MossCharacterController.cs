using UnityEngine;

namespace UnityMoss
{
    /// <summary>
    /// Lightweight kinematic motor over a MossRigidbody/MossCapsuleCollider pair.
    /// This is a kinematic movement helper, not a feature-equivalent replacement for Unity's CharacterController.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    [RequireComponent(typeof(MossRigidbody), typeof(MossCapsuleCollider))]
    [AddComponentMenu("Physics/Moss Character Controller")]
    public sealed class MossCharacterController : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float moveSpeed = 5f;
        [SerializeField] private float gravity = -9.81f;
        [SerializeField, Min(0f)] private float jumpSpeed = 5f;
        private MossRigidbody body;
        private Vector3 planarVelocity;
        private float verticalVelocity;
        private void Awake()
        {
            body = GetComponent<MossRigidbody>();
            body.BodyType = MossBodyType.Kinematic;
        }
        public void Move(Vector3 worldMove, bool jump = false, bool grounded = false)
        {
            planarVelocity = Vector3.ClampMagnitude(worldMove, 1f) * moveSpeed;
            if (grounded && verticalVelocity < 0f) verticalVelocity = -1f;
            if (jump && grounded) verticalVelocity = jumpSpeed;
        }
        private void FixedUpdate()
        {
            if (body == null || !body.IsCreated) return;
            verticalVelocity += gravity * Time.fixedDeltaTime;
            Vector3 velocity = planarVelocity + Vector3.up * verticalVelocity;
            body.transform.position += velocity * Time.fixedDeltaTime;
        }
    }
}
