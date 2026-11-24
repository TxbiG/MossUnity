using UnityEngine;

namespace UnityMoss
{
    /// <summary>Basic force-based vehicle motor. Steering, suspension and wheel contact are deliberately separate modules.</summary>
    [RequireComponent(typeof(MossRigidbody))]
    [AddComponentMenu("Physics/Moss Vehicle Motor")]
    public sealed class MossVehicleMotor : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float driveForce = 1500f;
        [SerializeField, Min(0f)] private float brakeForce = 2500f;
        private MossRigidbody body;
        private float throttle, brake;
        private void Awake() => body = GetComponent<MossRigidbody>();
        public void SetInput(float throttleInput, float brakeInput)
        {
            throttle = Mathf.Clamp(throttleInput, -1f, 1f);
            brake = Mathf.Clamp01(brakeInput);
        }
        private void FixedUpdate()
        {
            if (body == null || !body.IsCreated) return;
            body.AddForce(transform.forward * throttle * driveForce);
            if (brake > 0f) body.AddForce(-body.GetLinearVelocity() * brake * brakeForce);
        }
    }
}
