using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>Lets the founder use the employees' gestures on top of their own animation.</summary>
    public sealed class FounderGesture : MonoBehaviour
    {
        private CrewActor _actor;

        public static FounderGesture Play(GameObject body, CrewAct act, float seconds)
        {
            if (body == null) return null;
            if (!body.TryGetComponent<FounderGesture>(out var gesture)) gesture = body.AddComponent<FounderGesture>();
            if (gesture._actor == null && !body.TryGetComponent(out gesture._actor)) gesture._actor = body.AddComponent<CrewActor>();
            gesture._actor.Begin(act, seconds);
            return gesture;
        }

        /// <summary>Runs after the animation clip has posed the body.</summary>
        private void LateUpdate() => Advance(Time.deltaTime);

        public void Advance(float seconds)
        {
            if (_actor != null) _actor.Overlay(seconds);
        }
    }
}
