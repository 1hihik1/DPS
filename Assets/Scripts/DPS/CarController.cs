using System.Collections;
using UnityEngine;
using TMPro;

namespace DPS
{
    /// <summary>
    /// One approaching car. Drives from spawn toward the stop line, reacts to the baton, rolls its
    /// window down, offers a bribe when configured, and drives away or is impounded on a decision.
    ///
    /// Motion is scripted rather than rigidbody-driven: a physics car on Quest is a constant source
    /// of jitter and tunnelling, and the player can never push it anyway.
    /// </summary>
    public class CarController : MonoBehaviour
    {
        public enum CarState
        {
            Approaching,
            Braking,
            Waiting,
            Leaving,
            Done,
        }

        [Header("Route")]
        // Spawn Z is owned by ShiftManager (it builds the CarController.Pose), so it is not
        // duplicated here; a second copy would silently disagree with the spawner.
        [Tooltip("Z where the car must stop for inspection.")]
        [SerializeField] float stopZ = 0f;

        [Tooltip("Z where a released car is despawned.")]
        [SerializeField] float despawnZ = 40f;

        [SerializeField] float approachSpeed = 5.5f;
        [SerializeField] float leaveSpeed = 9f;

        [Tooltip("A signal is ignored once the car is closer than this to the stop line.")]
        [SerializeField] float minSignalDistance = 2f;

        [Tooltip("An unsignalled car past stopZ + this counts as missed.")]
        [SerializeField] float missedZOffset = 4f;

        [Header("Visuals")]
        [Tooltip("Container the artists swap meshes inside.")]
        [SerializeField] Transform visuals;

        [SerializeField] Renderer bodyRenderer;

        [Tooltip("Extra panels (trunk walls, lid) tinted with the body colour.")]
        [SerializeField] Renderer[] bodyPanels;

        [Tooltip("Any further renderers (e.g. the trunk lid) tinted together with the body.")]
        [SerializeField] Renderer[] extraBodyRenderers;

        [SerializeField] Transform driverWindow;
        [SerializeField] Vector3 windowClosedLocalPos;
        [SerializeField] Vector3 windowOpenLocalPos;
        [SerializeField] float windowDuration = 0.8f;

        [Header("TMP labels")]
        [SerializeField] TMP_Text frontPlate;
        [SerializeField] TMP_Text rearPlate;
        [SerializeField] TMP_Text dialogueText;

        [Tooltip("Canvas holding the dialogue bubble; hidden until the car stops.")]
        [SerializeField] GameObject dialogueRoot;

        [Tooltip("Canvas holding the bribe offer; hidden unless a bribe is offered.")]
        [SerializeField] GameObject bribeRoot;

        [Header("Interaction anchors")]
        [Tooltip("Point the breathalyzer must reach.")]
        [SerializeField] Transform breathZone;

        [Tooltip("Where the cash bundle is spawned.")]
        [SerializeField] Transform cashSpawn;

        [SerializeField] TrunkInteractable trunk;

        [Tooltip("Contraband cargo in the trunk, shown only for smuggling cars.")]
        [SerializeField] GameObject contrabandRoot;

        [SerializeField] TMP_Text contrabandText;

        [Header("Lights")]
        [Tooltip("Headlights, which are kept shadowless for Quest.")]
        [SerializeField] Light[] headlights;

        [Header("Audio")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip hornClip;
        [SerializeField] AudioClip engineClip;

        [Header("Bribe")]
        [SerializeField] CashBundle cashPrefab;

        [Header("Passport")]
        [Tooltip("Booklet handed through the driver's window; data comes from CarData.")]
        [SerializeField] PassportItem passportPrefab;

        [Tooltip("Where the passport appears. Falls back to cashSpawn + 0.25 m along +Z.")]
        [SerializeField] Transform passportSpawn;

        [Header("Behaviour")]
        [Tooltip("Seconds to wait at the line before the player is nudged with a horn.")]
        [SerializeField] float patienceSeconds = 8f;

        CarState m_State = CarState.Approaching;
        float m_Speed;
        float m_BrakeDecel;
        Coroutine m_WindowAnim;
        float m_WaitStartedAt;
        bool m_Honked;
        bool m_BribeTaken;
        bool m_InspectionDone;
        bool m_WindowOpen;
        bool m_ContrabandVoicePlayed;
        CashBundle m_Cash;
        PassportItem m_Passport;

        public CarData Data { get; private set; }
        public CarState State => m_State;
        public bool IsWindowOpen => m_WindowOpen;
        public Transform BreathZone => breathZone;
        public TrunkInteractable Trunk => trunk;
        public bool BribeTaken => m_BribeTaken;
        public bool WasInspected => m_InspectionDone;
        public bool IsActive => m_State != CarState.Done;

        /// <summary>Driver patience multiplier set by the shift difficulty (Calm &gt; 1, Hard &lt; 1).</summary>
        public float PatienceScale { get; set; } = 1f;

        /// <summary>Raised when the car reaches the stop line and is ready to inspect.</summary>
        public event System.Action<CarController> Arrived;

        /// <summary>Raised when the car drives past the booth because nobody waved it down.</summary>
        public event System.Action<CarController> Missed;

        void Awake()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;

            // Quest budget: headlights must never cast shadows.
            if (headlights != null)
            {
                foreach (var light in headlights)
                {
                    if (light == null)
                        continue;
                    light.shadows = LightShadows.None;
                }
            }

            if (windowClosedLocalPos == Vector3.zero && driverWindow != null)
                windowClosedLocalPos = driverWindow.localPosition;

            HideBubble();

            if (trunk != null)
                trunk.Opened += OnTrunkOpened;
        }

        /// <summary>Sets up the car for one shift slot and starts it moving.</summary>
        public void Initialise(CarData data, CarController.Pose spawn)
        {
            Data = data;
            m_State = CarState.Approaching;
            m_Speed = approachSpeed;
            m_Honked = false;
            m_BribeTaken = false;
            m_InspectionDone = false;
            m_WindowOpen = false;
            m_ContrabandVoicePlayed = false;

            transform.position = spawn.position;
            transform.rotation = spawn.rotation;

            ApplyAppearance();

            if (dialogueRoot != null)
                dialogueRoot.SetActive(false);

            if (bribeRoot != null)
                bribeRoot.SetActive(false);

            if (trunk != null)
                trunk.Close();

            if (driverWindow != null)
                driverWindow.localPosition = windowClosedLocalPos;

            var engine = SimpleAudioSynth.Resolve(SfxNames.Engine, engineClip);
            if (engine != null && audioSource != null)
            {
                audioSource.clip = engine;
                audioSource.loop = true;
                audioSource.volume = 0.35f;
                audioSource.Play();
            }
        }

        /// <summary>Simple struct so the spawn transform can be passed without a Transform ref.</summary>
        public struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        void ApplyAppearance()
        {
            if (Data == null)
                return;

            if (frontPlate != null)
                frontPlate.text = Data.plate;

            if (rearPlate != null)
                rearPlate.text = Data.plate;

            if (bodyRenderer != null)
            {
                // MaterialPropertyBlock keeps every car sharing one material, so the whole
                // fleet renders from a single draw setup instead of one material per car.
                var block = new MaterialPropertyBlock();
                bodyRenderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", Data.bodyColor);
                block.SetColor("_Color", Data.bodyColor);
                bodyRenderer.SetPropertyBlock(block);

                if (bodyPanels != null)
                {
                    foreach (var panel in bodyPanels)
                    {
                        if (panel != null)
                            panel.SetPropertyBlock(block);
                    }
                }

                if (extraBodyRenderers != null)
                {
                    foreach (var extra in extraBodyRenderers)
                    {
                        if (extra != null)
                            extra.SetPropertyBlock(block);
                    }
                }
            }

            if (contrabandRoot != null)
                contrabandRoot.SetActive(Data.hasContraband);

            if (contrabandText != null)
                contrabandText.text = Data.contrabandLabel;

            // Fallback only: when a voice line plays, the subtitle is replaced with the spoken phrase.
            if (dialogueText != null)
                dialogueText.text = Data.driverLine;
        }

        void Update()
        {
            switch (m_State)
            {
                case CarState.Approaching:
                    UpdateApproaching();
                    break;
                case CarState.Braking:
                    UpdateBraking();
                    break;
                case CarState.Waiting:
                    UpdateWaiting();
                    break;
                case CarState.Leaving:
                    UpdateLeaving();
                    break;
            }
        }

        void UpdateApproaching()
        {
            // Unsignalled traffic keeps highway speed and drives straight past the booth.
            m_Speed = Mathf.MoveTowards(m_Speed, approachSpeed, 4f * Time.deltaTime);
            Advance();

            if (transform.position.z < stopZ + missedZOffset)
                return;

            m_State = CarState.Leaving;
            Missed?.Invoke(this);
        }

        /// <summary>
        /// Called by the baton when the player signals this car down. Returns false when the car
        /// is already too close to the line to stop smoothly, or is not approaching.
        /// </summary>
        public bool SignalToStop()
        {
            if (m_State != CarState.Approaching)
                return false;

            var distance = stopZ - transform.position.z;
            if (distance < minSignalDistance)
                return false;

            // Constant deceleration that brings the current speed to zero exactly at the line.
            m_BrakeDecel = Mathf.Max(0.5f, m_Speed * m_Speed / (2f * distance));
            m_State = CarState.Braking;
            return true;
        }

        void UpdateBraking()
        {
            var distance = Mathf.Max(0f, stopZ - transform.position.z);
            var targetSpeed = Mathf.Min(approachSpeed, Mathf.Sqrt(2f * m_BrakeDecel * distance));
            m_Speed = Mathf.Max(0.25f, targetSpeed);

            var p = transform.position;
            p.z = Mathf.Min(stopZ, p.z + m_Speed * Time.deltaTime);
            transform.position = p;

            if (stopZ - p.z <= 0.01f)
                BeginWait();
        }

        void Advance()
        {
            var p = transform.position;
            p.z += m_Speed * Time.deltaTime;
            transform.position = p;
        }

        void BeginWait()
        {
            m_State = CarState.Waiting;
            m_WaitStartedAt = Time.time;
            m_Speed = 0f;

            var p = transform.position;
            p.z = stopZ;
            transform.position = p;

            OpenWindow();
            ShowBubble();

            var bribeNow = Data != null && Data.offersBribe;
            if (bribeNow)
                SpawnBribe(announce: false);

            SpawnPassport();

            PlayArrivalVoice(bribeNow);
            Arrived?.Invoke(this);
        }

        /// <summary>Exactly one arrival line: bribe offer, then drunk, then sober. Subtitle = spoken phrase.</summary>
        void PlayArrivalVoice(bool bribeNow)
        {
            var pos = VoicePosition;
            UnityEngine.AudioClip clip;
            if (bribeNow && VoiceLinePlayer.HasClips(VoiceLinePlayer.BribeOffer))
                clip = VoiceLinePlayer.Play(VoiceLinePlayer.BribeOffer, pos);
            else if (Data != null && Data.isDrunk && VoiceLinePlayer.HasClips(VoiceLinePlayer.StopDrunk))
                clip = VoiceLinePlayer.Play(VoiceLinePlayer.StopDrunk, pos);
            else
                clip = VoiceLinePlayer.Play(VoiceLinePlayer.StopSober, pos);

            SetSubtitle(clip);
        }

        void SetSubtitle(UnityEngine.AudioClip clip)
        {
            if (clip == null || dialogueText == null)
                return; // no voice: keep the CarData.driverLine fallback text

            dialogueText.text = VoiceLinePlayer.ClipLabel(clip);
        }

        Vector3 VoicePosition => driverWindow != null ? driverWindow.position : transform.position;

        void OnTrunkOpened()
        {
            if (m_ContrabandVoicePlayed || Data == null || !Data.hasContraband)
                return;

            m_ContrabandVoicePlayed = true;
            SetSubtitle(VoiceLinePlayer.Play(VoiceLinePlayer.TrunkContraband, VoicePosition));
        }

        // Impatient can't come sooner than this base time after the stop, regardless of serialized
        // patienceSeconds; shift difficulty (PatienceScale) still scales it.
        const float kMinPatienceSeconds = 12f;

        void UpdateWaiting()
        {
            if (m_Honked)
                return;

            // Never stack on active speech and never lose the line: while any voice plays,
            // patience restarts. It counts silence after the main phrase, not time since the stop.
            if (VoiceLinePlayer.IsPlaying)
            {
                m_WaitStartedAt = Time.time;
                return;
            }

            if (Time.time - m_WaitStartedAt < Mathf.Max(patienceSeconds, kMinPatienceSeconds) * PatienceScale)
                return;

            m_Honked = true;
            SimpleAudioSynth.Play(audioSource, hornClip, SfxNames.Honk, 0.5f);
            // interrupt=false never cuts off active speech; subtitle follows only when it plays.
            SetSubtitle(VoiceLinePlayer.Play(VoiceLinePlayer.Impatient, VoicePosition, interrupt: false));
        }

        void UpdateLeaving()
        {
            m_Speed = Mathf.MoveTowards(m_Speed, leaveSpeed, 6f * Time.deltaTime);
            Advance();

            if (transform.position.z < despawnZ)
                return;

            m_State = CarState.Done;
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- window

        void OpenWindow()
        {
            if (driverWindow == null || m_WindowOpen)
                return;

            m_WindowOpen = true;

            if (m_WindowAnim != null)
                StopCoroutine(m_WindowAnim);

            m_WindowAnim = StartCoroutine(WindowRoutine(windowOpenLocalPos));
        }

        IEnumerator WindowRoutine(Vector3 target)
        {
            var start = driverWindow.localPosition;
            var t = 0f;

            while (t < windowDuration)
            {
                t += Time.deltaTime;
                var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / windowDuration));
                driverWindow.localPosition = Vector3.Lerp(start, target, k);
                yield return null;
            }

            driverWindow.localPosition = target;
            m_WindowAnim = null;
        }

        // --------------------------------------------------------------- bubbles

        void ShowBubble()
        {
            if (dialogueRoot == null)
                return;

            dialogueRoot.SetActive(true);

            if (bribeRoot != null && Data != null && Data.offersBribe)
                bribeRoot.SetActive(true);
        }

        void HideBubble()
        {
            if (dialogueRoot != null)
                dialogueRoot.SetActive(false);

            if (bribeRoot != null)
                bribeRoot.SetActive(false);
        }

        // ---------------------------------------------------------------- bribe

        /// <param name="announce">
        /// Plays Bribe_Offer when the cash appears. False on the arrival frame, where the arrival
        /// line already covers the offer.
        /// </param>
        void SpawnBribe(bool announce = true)
        {
            if (cashPrefab == null || cashSpawn == null)
                return;

            var bundle = Instantiate(cashPrefab, cashSpawn.position, cashSpawn.rotation);
            bundle.Configure(5000);
            bundle.name = "CashBundle";
            m_Cash = bundle;

            if (announce)
                SetSubtitle(VoiceLinePlayer.Play(VoiceLinePlayer.BribeOffer, VoicePosition));
        }

        /// <summary>An offer nobody banked leaves with the driver instead of hanging in the air.</summary>
        void RetractBribe()
        {
            // Consume also cancels any hand still holding it, so a stale bundle can never be
            // credited to the next car.
            if (m_Cash != null && m_Cash.CanBeCollected)
                m_Cash.Consume();

            m_Cash = null;
        }

        void ClearCargo()
        {
            var spawner = GetComponent<TrunkCargoSpawner>();
            if (spawner != null)
                spawner.Clear();
        }

        // ------------------------------------------------------------- passport

        /// <summary>Where the booklet appears: the tuned anchor, or the bribe spot pushed toward the driver.</summary>
        bool TryGetPassportPose(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (passportSpawn != null)
            {
                position = passportSpawn.position;
                rotation = passportSpawn.rotation;
                return true;
            }

            if (cashSpawn == null)
                return false;

            // Next to the bribe, one quarter metre further along the car so the two props do not
            // spawn inside each other; the parent's forward is the car's own +Z.
            var forward = cashSpawn.parent != null ? cashSpawn.parent.forward : cashSpawn.forward;
            position = cashSpawn.position + forward * 0.25f;
            rotation = cashSpawn.rotation;
            return true;
        }

        void SpawnPassport()
        {
            if (passportPrefab == null || Data == null)
                return;

            Vector3 position;
            Quaternion rotation;
            if (!TryGetPassportPose(out position, out rotation))
                return;

            var passport = Instantiate(passportPrefab, position, rotation);
            passport.name = "Passport";
            passport.Configure(Data);
            m_Passport = passport;
        }

        /// <summary>
        /// The document leaves with the driver: a booklet left in the player's hand after the
        /// decision would still be readable and could be mistaken for the next car's.
        /// </summary>
        void RetractPassport()
        {
            if (m_Passport != null && m_Passport.CanBeInspected)
                m_Passport.Consume();

            m_Passport = null;
        }

        void OnDestroy()
        {
            if (trunk != null)
                trunk.Opened -= OnTrunkOpened;

            RetractBribe();
            RetractPassport();
            ClearCargo();
        }

        /// <summary>Called by the bribe box when this car's money is banked.</summary>
        public void MarkBribeTaken()
        {
            m_BribeTaken = true;

            if (bribeRoot != null)
                bribeRoot.SetActive(false);
        }

        /// <summary>Called by the breathalyzer after a reading.</summary>
        public void OnInspectedWithTool()
        {
            m_InspectionDone = true;
        }

        // -------------------------------------------------------------- decisions

        /// <summary>Barrier up: the car drives off toward +Z.</summary>
        public void Release()
        {
            if (m_State == CarState.Leaving || m_State == CarState.Done)
                return;

            HideBubble();
            RetractBribe();
            RetractPassport();
            ClearCargo();

            if (trunk != null && trunk.IsOpen)
                trunk.Close();

            if (audioSource != null)
                audioSource.Stop();

            m_State = CarState.Leaving;
            m_Speed = 1.5f;
        }

        /// <summary>Impounded: remove the car immediately.</summary>
        public void Impound()
        {
            m_State = CarState.Done;
            // The passport is a root object of its own, so destroying the car would leave it behind.
            RetractPassport();
            RetractBribe();
            ClearCargo();

            if (audioSource != null)
                audioSource.Stop();

            Destroy(gameObject);
        }
    }
}
