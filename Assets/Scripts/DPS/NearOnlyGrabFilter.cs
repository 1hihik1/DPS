using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DPS
{
    /// <summary>
    /// Restricts a grabbable prop to direct hand interaction: hover/select is only allowed when the
    /// interactor (hand/controller) is within <see cref="maxDistance"/> of the prop's colliders,
    /// so the far laser can neither highlight nor snap props from a distance. UI rays are unaffected.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class NearOnlyGrabFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
    {
        [SerializeField] float maxDistance = 0.30f;

        XRGrabInteractable m_Grab;

        public bool canProcess => isActiveAndEnabled;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
        }

        void Start()
        {
            if (m_Grab != null)
            {
                // Kinematic tracking avoids physics fighting with the desk/player; XRI restores
                // the Rigidbody's original (non-kinematic) state on release, and throwing still works.
                m_Grab.movementType = XRBaseInteractable.MovementType.Kinematic;
                m_Grab.throwOnDetach = true;
                m_Grab.useDynamicAttach = true;
                m_Grab.attachEaseInTime = 0.15f;
            }

            var playerCC = FindAnyObjectByType<CharacterController>();
            if (playerCC == null)
                return;
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (col != null && !col.isTrigger)
                    Physics.IgnoreCollision(col, playerCC, true);
            }
        }

        void OnEnable()
        {
            if (m_Grab == null)
                m_Grab = GetComponent<XRGrabInteractable>();
            m_Grab.hoverFilters.Add(this);
            m_Grab.selectFilters.Add(this);
        }

        void OnDisable()
        {
            if (m_Grab == null)
                return;
            m_Grab.hoverFilters.Remove(this);
            m_Grab.selectFilters.Remove(this);
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
        {
            return IsNear(interactor);
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            // Keep a grab alive once it started (the prop travels with the hand).
            if (interactable != null && interactable.interactorsSelecting.Contains(interactor))
                return true;
            return IsNear(interactor);
        }

        bool IsNear(IXRInteractor interactor)
        {
            if (interactor == null || m_Grab == null)
                return false;

            if (interactor is NearFarInteractor nearFar &&
                nearFar.selectionRegion.Value == NearFarInteractor.Region.Far)
                return false;

            var origin = interactor.transform.position;
            var limitSqr = maxDistance * maxDistance;
            var colliders = m_Grab.colliders;
            if (colliders == null || colliders.Count == 0)
                return (m_Grab.transform.position - origin).sqrMagnitude <= limitSqr;

            foreach (var col in colliders)
            {
                if (col == null || !col.enabled)
                    continue;
                if ((col.ClosestPoint(origin) - origin).sqrMagnitude <= limitSqr)
                    return true;
            }

            return false;
        }
    }
}
