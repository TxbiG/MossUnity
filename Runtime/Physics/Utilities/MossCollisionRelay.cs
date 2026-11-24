using UnityEngine;

namespace UnityMoss
{
    /// <summary>Optional adapter for projects that prefer Unity-style SendMessage callbacks.</summary>
    [DisallowMultipleComponent]
    public sealed class MossCollisionRelay : MonoBehaviour
    {
        private MossRigidbody body;

        private void OnEnable()
        {
            body = GetComponent<MossRigidbody>();
            if (body == null) return;
            body.CollisionEnter += HandleCollisionEnter;
            body.CollisionStay += HandleCollisionStay;
            body.CollisionExit += HandleCollisionExit;
            body.TriggerEnter += HandleTriggerEnter;
            body.TriggerStay += HandleTriggerStay;
            body.TriggerExit += HandleTriggerExit;
        }

        private void OnDisable()
        {
            if (body == null) return;
            body.CollisionEnter -= HandleCollisionEnter;
            body.CollisionStay -= HandleCollisionStay;
            body.CollisionExit -= HandleCollisionExit;
            body.TriggerEnter -= HandleTriggerEnter;
            body.TriggerStay -= HandleTriggerStay;
            body.TriggerExit -= HandleTriggerExit;
            body = null;
        }

        private void HandleCollisionEnter(MossCollision e) => SendMessage("OnMossCollisionEnter", e, SendMessageOptions.DontRequireReceiver);
        private void HandleCollisionStay(MossCollision e) => SendMessage("OnMossCollisionStay", e, SendMessageOptions.DontRequireReceiver);
        private void HandleCollisionExit(MossCollision e) => SendMessage("OnMossCollisionExit", e, SendMessageOptions.DontRequireReceiver);
        private void HandleTriggerEnter(MossCollision e) => SendMessage("OnMossTriggerEnter", e, SendMessageOptions.DontRequireReceiver);
        private void HandleTriggerStay(MossCollision e) => SendMessage("OnMossTriggerStay", e, SendMessageOptions.DontRequireReceiver);
        private void HandleTriggerExit(MossCollision e) => SendMessage("OnMossTriggerExit", e, SendMessageOptions.DontRequireReceiver);
    }
}
