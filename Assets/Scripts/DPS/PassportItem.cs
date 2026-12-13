using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DPS
{
    /// <summary>
    /// The driver's opened passport: a grabbable booklet whose printed fields are filled from
    /// <see cref="CarData"/>. The document itself can be the offence, but nothing here says so -
    /// the player has to read the spread (expiry, absurd date/city, or the surname from the board).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PassportItem : MonoBehaviour
    {
        [Header("Grab")]
        [SerializeField] XRGrabInteractable grabInteractable;

        [Header("Printed fields")]
        [SerializeField] TMP_Text seriesText;
        [SerializeField] TMP_Text surnameText;
        [SerializeField] TMP_Text firstNameText;
        [SerializeField] TMP_Text patronymicText;
        [SerializeField] TMP_Text birthDateText;
        [SerializeField] TMP_Text birthPlaceText;
        [SerializeField] TMP_Text cityText;
        [SerializeField] TMP_Text issuedText;
        [SerializeField] TMP_Text expiryText;

        Rigidbody m_Body;
        bool m_Consumed;
        int m_DropFrame = -1;

        public bool IsHeld => grabInteractable != null && grabInteractable.isSelected;

        /// <summary>False once destroyed, so the car cannot hand the same booklet out twice.</summary>
        public bool CanBeInspected => !m_Consumed;

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();

            if (grabInteractable == null)
                grabInteractable = GetComponent<XRGrabInteractable>();

            GrabTuning.MakeHoldable(grabInteractable, m_Body);

            if (grabInteractable != null)
                grabInteractable.selectExited.AddListener(OnReleased);
        }

        void OnDestroy()
        {
            if (grabInteractable != null)
                grabInteractable.selectExited.RemoveListener(OnReleased);
        }

        // The booklet waits kinematic in the driver's hand. XRGrabInteractable restores that
        // kinematic flag in late-phase Detach, after this event, so physics is switched on one
        // frame later or a dropped passport would freeze in mid-air (same reason as CashBundle).
        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Body == null || m_Consumed)
                return;

            m_DropFrame = Time.frameCount;
        }

        void Update()
        {
            if (m_DropFrame < 0 || Time.frameCount <= m_DropFrame)
                return;

            m_DropFrame = -1;

            if (m_Consumed || IsHeld || m_Body == null)
                return;

            m_Body.isKinematic = false;
            m_Body.useGravity = true;
        }

        /// <summary>Prints one driver's data into the spread, one value per printed line.</summary>
        public void Configure(CarData data)
        {
            if (data == null)
                return;

            Set(seriesText, data.passportSeries);
            Set(surnameText, data.PassportSurname);
            Set(firstNameText, data.PassportGivenName);
            Set(patronymicText, data.PassportPatronymic);
            Set(birthDateText, data.passportBirthDate);
            Set(birthPlaceText, data.passportCity);
            Set(cityText, data.passportCity);
            Set(issuedText, data.passportIssueDate);
            Set(expiryText, "ГОДЕН ДО " + data.passportExpiryDate);
        }

        static void Set(TMP_Text label, string value)
        {
            if (label != null)
                label.text = value;
        }

        /// <summary>Removes the booklet, releasing any hand first so no interactor keeps a dead ref.</summary>
        public void Consume()
        {
            if (m_Consumed)
                return;

            m_Consumed = true;

            if (grabInteractable != null && grabInteractable.isSelected &&
                grabInteractable.interactionManager != null)
            {
                grabInteractable.interactionManager.CancelInteractableSelection(
                    (IXRSelectInteractable)grabInteractable);
            }

            Destroy(gameObject);
        }
    }
}
