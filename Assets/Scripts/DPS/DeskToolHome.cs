using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DPS
{
    /// <summary>
    /// Remembers a booth tool's resting pose on the desk and brings it back when it is lost
    /// (dropped on the floor/road, thrown far away or fallen out of the world).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DeskToolHome : MonoBehaviour
    {
        const float k_OutOfWorldY = -0.5f;
        const float k_FloorY = 0.55f;
        const float k_MaxDistance = 3.0f;
        const float k_ReturnDelay = 3.5f;

        static readonly List<DeskToolHome> s_All = new List<DeskToolHome>();

        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        Rigidbody m_Body;
        XRGrabInteractable m_Grab;
        float m_LostTimer;

        public Vector3 homePosition => m_HomePosition;
        public Quaternion homeRotation => m_HomeRotation;

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            m_Grab = GetComponent<XRGrabInteractable>();
            m_HomePosition = transform.position;
            m_HomeRotation = transform.rotation;
        }

        void OnEnable() => s_All.Add(this);

        void OnDisable() => s_All.Remove(this);

        void Start()
        {
            if (m_Body != null)
                m_Body.Sleep();
        }

        void Update()
        {
            if (m_Grab != null && m_Grab.isSelected)
            {
                m_LostTimer = 0f;
                return;
            }

            var pos = transform.position;
            if (pos.y < k_OutOfWorldY)
            {
                ReturnHome();
                return;
            }

            if (pos.y < k_FloorY || Vector3.Distance(pos, m_HomePosition) > k_MaxDistance)
            {
                m_LostTimer += Time.deltaTime;
                if (m_LostTimer >= k_ReturnDelay)
                    ReturnHome();
            }
            else
            {
                m_LostTimer = 0f;
            }
        }

        /// <summary>Puts the tool back on its desk spot, optionally pulling it out of a hand.</summary>
        public void ReturnHome(bool forceRelease = false)
        {
            if (m_Grab != null && m_Grab.isSelected)
            {
                if (!forceRelease)
                    return;
                if (m_Grab.interactionManager != null)
                    m_Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)m_Grab);
            }

            if (m_Body != null && !m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }

            transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
            Physics.SyncTransforms();
            if (m_Body != null)
                m_Body.Sleep();
            m_LostTimer = 0f;
        }

        /// <summary>Returns every registered booth tool to the desk (used on shift start/end).</summary>
        public static void ReturnAllToDesk(bool forceRelease = true)
        {
            for (var i = s_All.Count - 1; i >= 0; i--)
            {
                if (s_All[i] != null)
                    s_All[i].ReturnHome(forceRelease);
            }
        }
    }
}
