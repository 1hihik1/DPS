using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace DPS
{
    public class VRButtonClickHelper : MonoBehaviour
    {
        InputAction m_LeftAxis;
        InputAction m_LeftBtn;
        InputAction m_RightAxis;
        InputAction m_RightBtn;
        bool m_LeftWasDown;
        bool m_RightWasDown;
        float m_LastClickTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindAnyObjectByType<VRButtonClickHelper>() != null)
                return;

            var go = new GameObject("DPS_VRButtonClickHelper");
            DontDestroyOnLoad(go);
            go.AddComponent<VRButtonClickHelper>();
        }

        void OnEnable()
        {
            m_LeftAxis = CreateAction("DPS_LeftTriggerAxis", "<XRController>{LeftHand}/trigger");
            m_LeftBtn = CreateAction("DPS_LeftTriggerBtn", "<XRController>{LeftHand}/triggerPressed");
            m_RightAxis = CreateAction("DPS_RightTriggerAxis", "<XRController>{RightHand}/trigger");
            m_RightBtn = CreateAction("DPS_RightTriggerBtn", "<XRController>{RightHand}/triggerPressed");
        }

        void OnDisable()
        {
            DisposeAction(ref m_LeftAxis);
            DisposeAction(ref m_LeftBtn);
            DisposeAction(ref m_RightAxis);
            DisposeAction(ref m_RightBtn);
        }

        static InputAction CreateAction(string name, string binding)
        {
            var action = new InputAction(name, InputActionType.PassThrough, binding);
            action.Enable();
            return action;
        }

        static void DisposeAction(ref InputAction action)
        {
            if (action == null) return;
            action.Disable();
            action.Dispose();
            action = null;
        }

        void Update()
        {
            bool leftDown = IsPressed(m_LeftAxis) || IsPressed(m_LeftBtn)
                || IsXRTriggerDown(UnityEngine.XR.XRNode.LeftHand);
            bool rightDown = IsPressed(m_RightAxis) || IsPressed(m_RightBtn)
                || IsXRTriggerDown(UnityEngine.XR.XRNode.RightHand);

            if (leftDown && !m_LeftWasDown)
                TryClick("Left");

            if (rightDown && !m_RightWasDown)
                TryClick("Right");

            m_LeftWasDown = leftDown;
            m_RightWasDown = rightDown;

#if UNITY_EDITOR
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                TryClick(null);
#endif
        }

        static bool IsPressed(InputAction action) => action != null && action.ReadValue<float>() > 0.5f;

        static bool IsXRTriggerDown(UnityEngine.XR.XRNode node)
        {
            var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid)
                return false;
            if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool pressed) && pressed)
                return true;
            if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float val) && val > 0.5f)
                return true;
            return false;
        }

        void TryClick(string sideFilter)
        {
            if (Time.unscaledTime - m_LastClickTime < 0.25f)
                return;

            var all = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var mb in all)
            {
                if (!mb.isActiveAndEnabled || !(mb is IUIInteractor ui))
                    continue;

                if (sideFilter != null && !HasSideInHierarchy(mb.transform, sideFilter))
                    continue;

                if (!ui.TryGetUIModel(out TrackedDeviceModel model))
                    continue;

                Button btn = null;
                if (model.currentRaycast.gameObject != null)
                    btn = model.currentRaycast.gameObject.GetComponentInParent<Button>();

                if (btn == null)
                    btn = RaycastButtons(new Ray(model.position, model.orientation * Vector3.forward));

                if (btn != null && btn.IsInteractable() && btn.gameObject.activeInHierarchy)
                {
                    m_LastClickTime = Time.unscaledTime;
                    btn.onClick.Invoke();
                    return;
                }
            }
        }

        static Button RaycastButtons(Ray ray)
        {
            Button best = null;
            float bestDist = 6f;

            var buttons = FindObjectsByType<Button>(FindObjectsSortMode.None);
            foreach (var btn in buttons)
            {
                if (!btn.IsInteractable() || !btn.gameObject.activeInHierarchy)
                    continue;

                var rt = btn.GetComponent<RectTransform>();
                if (rt == null)
                    continue;

                var plane = new Plane(rt.forward, rt.position);
                if (!plane.Raycast(ray, out float dist) || dist <= 0.05f || dist >= bestDist)
                    continue;

                Vector3 localHit = rt.InverseTransformPoint(ray.GetPoint(dist));
                if (rt.rect.Contains(new Vector2(localHit.x, localHit.y)))
                {
                    bestDist = dist;
                    best = btn;
                }
            }

            return best;
        }

        static bool HasSideInHierarchy(Transform t, string side)
        {
            while (t != null)
            {
                if (t.name.Contains(side))
                    return true;
                t = t.parent;
            }
            return false;
        }
    }
}