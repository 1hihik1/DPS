using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DPS
{
    /// <summary>End-of-shift tally shown on the summary board.</summary>
    public struct ShiftResult
    {
        public int carsHandled;
        public int carsCorrect;
        public int carsWrong;
        public int cleanReleased;
        public int carsDetained;
        public int violatorsReleased;
        public int innocentDetained;
        public int bribesTaken;
        public int bribeMoney;
        public int money;
        public int carsPlanned;
        public float seconds;

        public int AccuracyPercent => carsHandled == 0 ? 0 : Mathf.RoundToInt(carsCorrect * 100f / carsHandled);
    }

    /// <summary>
    /// Runs one shift: spawns cars, hands each stopped car to the player, listens to the baton,
    /// the desk buttons, the breathalyzer, the trunk and the bribe box, then scores the player.
    ///
    /// Every reference is optional. Anything left unwired in the Inspector is simply skipped, so
    /// the script is safe to drop into the scene before the Phase 3 props exist.
    /// </summary>
    public class ShiftManager : MonoBehaviour
    {
        public static ShiftManager Instance { get; private set; }

        [Header("Prefab")]
        [Tooltip("Car prefab. Its CarController drives itself once Initialise is called.")]
        [SerializeField] CarController carPrefab;

        [Tooltip("Car variants picked per slot. Empty falls back to Car Prefab; every variant appears at least once per shift.")]
        public GameObject[] carPrefabs;

        [Header("Route")]
        [Tooltip("Lane centre where cars are spawned.")]
        [SerializeField] float laneX = 0.6f;

        [SerializeField] float spawnZ = -35f;

        [Tooltip("Cars face +Z, i.e. toward the booth and the barrier.")]
        [SerializeField] float spawnYaw = 0f;

        [Header("Shift")]
        [Tooltip("Start immediately on Play. Off when a start board drives BeginShift.")]
        [FormerlySerializedAs("autoStart")]
        [SerializeField] bool autoStartOnPlay = false;

        [SerializeField, Min(1)] int carsPerShift = 5;
        [Tooltip("Shift length in seconds; 0 = no time limit.")]
        [SerializeField, Min(0f)] float shiftSeconds = 240f;
        [SerializeField] ShiftDifficulty difficulty = ShiftDifficulty.Normal;
        [SerializeField] int seed;

        [Tooltip("Delay between a cleared car and the next spawn.")]
        [SerializeField] float spawnInterval = 1.2f;

        [Header("Economy")]
        [SerializeField] int detainCorrectReward = 1000;
        [SerializeField] int releaseCorrectReward = 500;
        [SerializeField] int releaseViolatorPenalty = 1500;
        [SerializeField] int detainInnocentPenalty = 800;
        [Tooltip("Bribe value added to the player's pocket. Taking it is always a mistake.")]
        [SerializeField] int bribeValue = 5000;

        [Header("Scene wiring")]
        [SerializeField] PoliceBaton baton;
        [SerializeField] BreathalyzerTool breathalyzer;
        [SerializeField] BribeBox bribeBox;
        [SerializeField] DeskButton passButton;
        [SerializeField] DeskButton detainButton;

        [Tooltip("Barrier arm pivot. Rotates up while a released car drives away.")]
        [SerializeField] Transform barrierArm;

        [SerializeField] float barrierOpenAngle = -78f;

        [Tooltip("Local hinge axis. The Phase 1 arm extends along -X, so it lifts around Z.")]
        [SerializeField] Vector3 barrierOpenAxis = Vector3.forward;
        [SerializeField] float barrierDuration = 0.7f;

        [Header("Beacon")]
        [Tooltip("Roof beacon light. Off while idle, flashes red/blue briefly on a detain.")]
        [SerializeField] Light beaconLight;

        [SerializeField] float beaconFlashSeconds = 3f;
        [SerializeField] float beaconPeriod = 0.18f;
        [SerializeField] float beaconIntensity = 3f;

        [Header("UI")]
        [Tooltip("Wanted board - shows the plate and crime to look out for.")]
        [SerializeField] TMP_Text wantedPlateText;

        [SerializeField] TMP_Text wantedCrimeText;

        [Tooltip("Wanted poster graphic; one of 4 baked suspects chosen at random per shift.")]
        [SerializeField] Image wantedBoardImage;

        [Tooltip("4 wanted posters (ui_wanted_bg_1..4).")]
        [SerializeField] Sprite[] wantedPosters;

        [Tooltip("Desk HUD: cars remaining, timer, money.")]
        [SerializeField] TMP_Text statusText;

        [Tooltip("Seconds a hint (e.g. a missed car) stays on the status line.")]
        [SerializeField] float hintSeconds = 3f;

        [Tooltip("Start panel, hidden once a shift begins.")]
        [SerializeField] GameObject startRoot;

        [Tooltip("Root of the shift summary panel.")]
        [SerializeField] GameObject summaryRoot;

        [SerializeField] TMP_Text summaryText;

        [Header("Summary board value fields (ui_summary_bg has labels + boxes baked)")]
        [SerializeField] TMP_Text summaryDetainedText;

        [SerializeField] TMP_Text summaryErrorsText;

        [SerializeField] TMP_Text summaryBribesText;

        [SerializeField] TMP_Text summaryVerdictText;

        [Tooltip("Humorous verdict remark + one-line breakdown under the verdict box.")]
        [SerializeField] TMP_Text summaryCommentText;

        [Header("Audio")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip sirenClip;
        [SerializeField] AudioClip cashClip;

        readonly List<CarData> m_Plan = new List<CarData>();
        readonly List<CarController> m_PlanPrefabs = new List<CarController>();
        System.Random m_Rng;
        int m_Spawned;
        int m_Handled;
        int m_Correct;
        int m_Wrong;
        int m_CleanReleased;
        int m_ViolatorsReleased;
        int m_InnocentDetained;
        int m_Bribes;
        int m_BribeMoney;
        int m_Detained;
        int m_Money;
        Coroutine m_BeaconRoutine;
        int m_Releasing;
        float m_ShiftStart;
        float m_NextSpawnTime;
        bool m_Running;
        bool m_SummaryShown;
        string m_WantedPlate;
        string m_WantedCrime;
        // Poster picked once per shift so the passport of a fake document can name its suspect.
        int m_PosterIndex = -1;
        string m_WantedSurname;
        // Wanted car the player let drive past: it returns after m_WantedDelay other cars.
        CarData m_DeferredWanted;
        int m_WantedDelay;
        readonly List<CarController> m_Variants = new List<CarController>();
        CarController m_LastPrefab;
        Quaternion m_BarrierHome;
        int m_LastStatusSeconds = -1;
        int m_LastStatusCars = -1;
        int m_LastStatusMoney = int.MinValue;
        float m_HintUntil;

        public CarController ActiveCar { get; private set; }
        public bool IsRunning => m_Running;
        public int CarsRemaining => Mathf.Max(0, carsPerShift - m_Handled);
        public int Money => m_Money;

        public static readonly float[] DurationPresets = { 120f, 240f, 360f, 0f };
        public static readonly int[] CarPresets = { 3, 5, 8, 10 };

        /// <summary>Shift length in seconds; 0 means unlimited. Applied on the next BeginShift.</summary>
        public float shiftDurationSeconds { get => shiftSeconds; set => shiftSeconds = Mathf.Max(0f, value); }
        public int CarsPerShift { get => carsPerShift; set => carsPerShift = Mathf.Max(1, value); }
        public ShiftDifficulty Difficulty { get => difficulty; set => difficulty = value; }
        bool HasTimeLimit => shiftSeconds > 0f;

        /// <summary>Changes the settings between shifts; ignored while a shift is running.</summary>
        public void Configure(float seconds, int cars, ShiftDifficulty mode)
        {
            if (m_Running)
                return;

            shiftDurationSeconds = seconds;
            CarsPerShift = cars;
            Difficulty = mode;
        }

        public static string FormatDuration(float seconds)
        {
            if (seconds <= 0f)
                return "\u221E";
            var s = Mathf.RoundToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        Quaternion BarrierOpenRotation => m_BarrierHome * Quaternion.AngleAxis(barrierOpenAngle, barrierOpenAxis);

        void Awake()
        {
            Instance = this;

            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.4f;

            if (barrierArm != null)
                m_BarrierHome = barrierArm.localRotation;

            if (summaryRoot != null)
                summaryRoot.SetActive(false);

            SetBeacon(false);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            Unsubscribe();
        }

        void Start()
        {
            if (autoStartOnPlay)
                BeginShift();
            else if (startRoot != null)
                startRoot.SetActive(true);
        }

        // ------------------------------------------------------------ shift setup

        /// <summary>Builds the shift plan and starts spawning. Idempotent.</summary>
        public void BeginShift()
        {
            if (m_Running)
                return;

            Unsubscribe();
            DeskToolHome.ReturnAllToDesk();

            m_Rng = new System.Random(seed == 0 ? System.Environment.TickCount : seed);
            m_Plan.Clear();
            m_DeferredWanted = null;
            m_WantedDelay = 0;
            m_LastPrefab = null;

            BuildPlan();

            m_Spawned = 0;
            m_Handled = 0;
            m_Correct = 0;
            m_Wrong = 0;
            m_CleanReleased = 0;
            m_ViolatorsReleased = 0;
            m_InnocentDetained = 0;
            m_Bribes = 0;
            m_BribeMoney = 0;
            m_Detained = 0;
            m_Money = 0;
            m_SummaryShown = false;
            m_Running = true;
            m_ShiftStart = Time.time;
            m_NextSpawnTime = Time.time;
            m_LastStatusSeconds = -1;
            m_LastStatusCars = -1;
            m_LastStatusMoney = int.MinValue;
            m_HintUntil = 0f;
            StopAllCoroutines();
            m_BeaconRoutine = null;
            m_Releasing = 0;

            if (barrierArm != null)
                barrierArm.localRotation = BarrierOpenRotation;

            if (summaryRoot != null)
                summaryRoot.SetActive(false);

            if (startRoot != null)
                startRoot.SetActive(false);

            Subscribe();
            UpdateWantedBoard();
            UpdateStatus();
            StartCoroutine(SpawnLoop());
        }

        /// <summary>
        /// One wanted car is placed in the plan, always at slot 2 or later, so the board is never
        /// trivially legible from the first car alone.
        /// </summary>
        void BuildPlan()
        {
            PickWantedPoster();

            var wantedIndex = carsPerShift >= 3
                ? 2 + m_Rng.Next(carsPerShift - 2)
                : Mathf.Max(0, carsPerShift - 1);

            m_WantedPlate = CarData.NewPlate(m_Rng);
            m_WantedCrime = null;

            for (var i = 0; i < carsPerShift; i++)
            {
                var isWanted = i == wantedIndex;
                m_Plan.Add(CarData.Create(i, isWanted, m_WantedPlate, m_Rng, difficulty, m_WantedSurname));
                if (isWanted)
                    m_WantedCrime = m_Plan[i].crimeDescription;
            }

            PlanPrefabs();
        }

        /// <summary>
        /// Chooses the wanted poster for this shift up front, before any car is generated, because
        /// the passport of the forged document case has to name the man the board is hunting.
        /// </summary>
        void PickWantedPoster()
        {
            m_PosterIndex = wantedPosters != null && wantedPosters.Length > 0 && m_Rng != null
                ? m_Rng.Next(wantedPosters.Length)
                : -1;

            m_WantedSurname = m_PosterIndex >= 0 && m_PosterIndex < CarData.WantedSurnames.Length
                ? CarData.WantedSurnames[m_PosterIndex]
                : null;
        }

        /// <summary>
        /// Picks a prefab per plan slot. Each valid variant is guaranteed a share of the shift
        /// (at least one car, two per ten), the rest are random. A missed slot gets a different model.
        /// </summary>
        void PlanPrefabs()
        {
            m_PlanPrefabs.Clear();

            var variants = m_Variants;
            variants.Clear();
            if (carPrefabs != null)
            {
                foreach (var go in carPrefabs)
                {
                    var c = go != null ? go.GetComponent<CarController>() : null;
                    if (c != null && !variants.Contains(c))
                        variants.Add(c);
                }
            }

            if (variants.Count == 0)
            {
                for (var i = 0; i < m_Plan.Count; i++)
                    m_PlanPrefabs.Add(carPrefab);
                return;
            }

            var guaranteed = Mathf.Max(1, m_Plan.Count / (2 * variants.Count));
            foreach (var v in variants)
                for (var i = 0; i < guaranteed && m_PlanPrefabs.Count < m_Plan.Count; i++)
                    m_PlanPrefabs.Add(v);

            while (m_PlanPrefabs.Count < m_Plan.Count)
                m_PlanPrefabs.Add(variants[m_Rng.Next(variants.Count)]);

            for (var i = m_PlanPrefabs.Count - 1; i > 0; i--)
            {
                var j = m_Rng.Next(i + 1);
                var tmp = m_PlanPrefabs[i];
                m_PlanPrefabs[i] = m_PlanPrefabs[j];
                m_PlanPrefabs[j] = tmp;
            }
        }

        /// <summary>
        /// Final touch before slot <paramref name="i"/> spawns: brings back a missed wanted car once its
        /// delay has run out (or on the last slot, so it can never be lost), and avoids the same model
        /// twice in a row by swapping with a later slot or picking another variant.
        /// </summary>
        void PrepareSlot(int i)
        {
            if (m_DeferredWanted != null)
            {
                if (m_WantedDelay <= 0 || i >= m_Plan.Count - 1)
                {
                    m_Plan[i] = m_DeferredWanted;
                    m_DeferredWanted = null;
                }
                else
                {
                    m_WantedDelay--;
                }
            }

            if (m_Variants.Count < 2 || m_PlanPrefabs[i] != m_LastPrefab)
                return;

            for (var j = i + 1; j < m_PlanPrefabs.Count; j++)
            {
                if (m_PlanPrefabs[j] == m_LastPrefab)
                    continue;

                var tmp = m_PlanPrefabs[i];
                m_PlanPrefabs[i] = m_PlanPrefabs[j];
                m_PlanPrefabs[j] = tmp;
                return;
            }

            m_PlanPrefabs[i] = PickPrefab(m_LastPrefab);
        }

        /// <summary>A random variant other than <paramref name="avoid"/> when more than one exists.</summary>
        CarController PickPrefab(CarController avoid)
        {
            if (m_Variants.Count == 0)
                return carPrefab;

            if (m_Variants.Count == 1)
                return m_Variants[0];

            var pick = m_Variants[m_Rng.Next(m_Variants.Count - 1)];
            return pick == avoid ? m_Variants[m_Variants.Count - 1] : pick;
        }

        void Subscribe()
        {
            if (baton != null)
                baton.Signalled += OnBatonSignalled;

            if (passButton != null)
                passButton.Pressed += OnButtonPressed;

            if (detainButton != null)
                detainButton.Pressed += OnButtonPressed;

            if (bribeBox != null)
                bribeBox.Collected += OnBribeCollected;
        }

        void Unsubscribe()
        {
            if (baton != null)
                baton.Signalled -= OnBatonSignalled;

            if (passButton != null)
                passButton.Pressed -= OnButtonPressed;

            if (detainButton != null)
                detainButton.Pressed -= OnButtonPressed;

            if (bribeBox != null)
                bribeBox.Collected -= OnBribeCollected;
        }

        // -------------------------------------------------------------- spawning

        IEnumerator SpawnLoop()
        {
            // Outer loop: a missed car re-queues its slot, possibly after the last spawn.
            while (m_Running)
            {
                while (m_Running && m_Spawned < m_Plan.Count)
                {
                    var wait = m_NextSpawnTime - Time.time;
                    if (wait > 0f)
                        yield return new WaitForSeconds(wait);

                    // Never stack two cars: wait for the previous one to be cleared.
                    while (m_Running && ActiveCar != null)
                        yield return null;

                    if (!m_Running)
                        yield break;

                    if (m_Spawned >= m_Plan.Count)
                        break;

                    PrepareSlot(m_Spawned);
                    SpawnCar(m_Plan[m_Spawned], m_PlanPrefabs[m_Spawned]);
                    m_Spawned++;
                }

                // All cars out; the shift ends once the last one is resolved and has left the booth,
                // otherwise EndShift's StopAllCoroutines would kill the beacon flash or strand a
                // released car.
                while (m_Running && m_Spawned >= m_Plan.Count && (ActiveCar != null || m_BeaconRoutine != null || m_Releasing > 0))
                    yield return null;

                if (m_Spawned >= m_Plan.Count)
                    break;
            }

            if (m_Running)
                EndShift();
        }

        void SpawnCar(CarData data, CarController prefab)
        {
            if (prefab == null)
                prefab = carPrefab;

            if (prefab == null)
            {
                // Without a prefab there is nothing to inspect; count the slot so the shift still
                // terminates instead of hanging forever.
                m_Handled++;
                m_Spawned = m_Plan.Count;
                return;
            }

            var pose = new CarController.Pose
            {
                position = new Vector3(laneX, 0f, spawnZ),
                rotation = Quaternion.Euler(0f, spawnYaw, 0f),
            };

            var car = Instantiate(prefab, pose.position, pose.rotation);
            m_LastPrefab = prefab;
            car.name = "Car_" + data.plate;

            car.Arrived += OnCarArrived;
            car.Missed += OnCarMissed;
            car.Initialise(data, pose);
            car.PatienceScale = difficulty == ShiftDifficulty.Calm ? 1.5f : difficulty == ShiftDifficulty.Hard ? 0.75f : 1f;

            ActiveCar = car;

            if (breathalyzer != null)
                breathalyzer.ResetDisplay();
        }

        void OnCarArrived(CarController car)
        {
            // Nothing to log yet; the arrival is what unlocks the player's tools.
        }

        // ------------------------------------------------------------- decisions

        void OnBatonSignalled()
        {
            if (ActiveCar == null || !ActiveCar.SignalToStop())
                return;

            // The lane is blocked in front of the stopping car until the player decides.
            StartCoroutine(RaiseBarrier(open: false));
        }

        void OnCarMissed(CarController car)
        {
            if (car != ActiveCar)
                return;

            car.Arrived -= OnCarArrived;
            car.Missed -= OnCarMissed;
            ActiveCar = null;

            // Re-queue the slot (an unchecked car never counts as handled), but with a brand-new
            // car: fresh data and a different model, so passing traffic never loops one car.
            m_Spawned = Mathf.Max(0, m_Spawned - 1);
            var missed = car.Data;
            if (missed != null && missed.isWanted)
            {
                // The wanted car comes back after 1-2 other cars instead of immediately.
                m_DeferredWanted = missed;
                m_WantedDelay = 1 + m_Rng.Next(2);
            }

            if (m_Spawned < m_Plan.Count)
            {
                m_Plan[m_Spawned] = CarData.Create(m_Spawned, false, m_WantedPlate, m_Rng, difficulty, m_WantedSurname);
                m_PlanPrefabs[m_Spawned] = PickPrefab(m_LastPrefab);
            }

            m_NextSpawnTime = Time.time + spawnInterval;
            ShowHint("Пропустили машину! Махните жезлом");
        }

        void ShowHint(string text)
        {
            m_HintUntil = Time.time + hintSeconds;
            if (statusText != null)
                statusText.text = text;
        }

        void OnButtonPressed(DeskButton.ButtonKind kind)
        {
            if (kind == DeskButton.ButtonKind.Pass)
                Judge(release: true);
            else
                Judge(release: false);
        }

        void OnBribeCollected(int amount)
        {
            if (ActiveCar == null || ActiveCar.Data == null || !ActiveCar.Data.offersBribe)
                return;

            m_Bribes++;
            var value = amount > 0 ? amount : bribeValue;
            m_BribeMoney += value;
            m_Money += value;
            ActiveCar.MarkBribeTaken();

            SimpleAudioSynth.Play(audioSource, cashClip, SfxNames.Bribe, 0.8f);
            VoiceLinePlayer.Play(VoiceLinePlayer.BribeAccept, ActiveCar.transform.position);
            UpdateStatus();
        }

        /// <summary>
        /// Resolves the active car. Releasing or detaining a car that is still driving in is
        /// ignored, so a mis-press before the stop line cannot score.
        /// </summary>
        void Judge(bool release)
        {
            var car = ActiveCar;
            if (car == null || car.Data == null)
                return;

            if (car.State != CarController.CarState.Waiting)
                return;

            var data = car.Data;
            var violation = data.HasViolation;
            var correct = release ? !violation : violation;

            ActiveCar = null;
            car.Arrived -= OnCarArrived;
            car.Missed -= OnCarMissed;

            m_Handled++;

            if (correct)
            {
                m_Correct++;
                m_Money += release ? releaseCorrectReward : detainCorrectReward;
            }
            else
            {
                m_Wrong++;

                if (release)
                {
                    m_ViolatorsReleased++;
                    m_Money -= releaseViolatorPenalty;
                }
                else
                {
                    m_InnocentDetained++;
                    m_Money -= detainInnocentPenalty;
                }
            }

            if (release && !violation)
                m_CleanReleased++;

            // Played before Impound() so the car position is still valid.
            VoiceLinePlayer.Play(release ? VoiceLinePlayer.Allow : VoiceLinePlayer.Detain, car.transform.position);

            if (release)
            {
                SimpleAudioSynth.Play(audioSource, null, SfxNames.Allow, 0.8f);
                StartCoroutine(ReleaseWithBarrier(car));
            }
            else
            {
                // Detained cars are impounded behind the barrier, so give the player the siren
                // cue and let it drive off camera rather than blinking out of existence.
                SimpleAudioSynth.Play(audioSource, sirenClip, SfxNames.Detain, 0.7f);
                m_Detained++;
                FlashBeacon();
                car.Impound();
                StartCoroutine(RaiseBarrier(open: true));
            }

            if (breathalyzer != null)
                breathalyzer.ResetDisplay();

            m_NextSpawnTime = Time.time + spawnInterval;
            UpdateStatus();
        }

        IEnumerator ReleaseWithBarrier(CarController car)
        {
            m_Releasing++;
            yield return RaiseBarrier(open: true);

            if (car != null)
            {
                car.Release();

                // Keep the shift alive until the car clears the arm; the barrier stays open
                // so the next car can flow through unless it is waved down.
                const float clearOfBarrierZ = 7f;
                while (car != null && car.transform.position.z < clearOfBarrierZ)
                    yield return null;
            }

            m_Releasing--;
        }

        IEnumerator RaiseBarrier(bool open)
        {
            if (barrierArm == null)
                yield break;

            var target = open ? BarrierOpenRotation : m_BarrierHome;
            var start = barrierArm.localRotation;
            var t = 0f;

            while (t < barrierDuration)
            {
                t += Time.deltaTime;
                var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / barrierDuration));
                barrierArm.localRotation = Quaternion.Slerp(start, target, k);
                yield return null;
            }

            barrierArm.localRotation = target;
        }

        // ------------------------------------------------------------- shift end

        void Update()
        {
            if (!m_Running)
                return;

            if (m_SummaryShown)
                return;

            var elapsed = Time.time - m_ShiftStart;
            if (!HasTimeLimit || elapsed < shiftSeconds)
            {
                UpdateStatus();
                return;
            }

            // Time is up. Abandon whatever car is on the line so the shift cannot stall.
            if (ActiveCar != null && ActiveCar.Data != null)
            {
                ActiveCar.Arrived -= OnCarArrived;
                ActiveCar.Impound();
                ActiveCar = null;
            }

            EndShift();
        }

        void EndShift()
        {
            if (!m_Running)
                return;

            m_Running = false;
            m_SummaryShown = true;
            StopAllCoroutines();
            m_BeaconRoutine = null;
            m_Releasing = 0;
            SetBeacon(false);
            DeskToolHome.ReturnAllToDesk();

            if (ActiveCar != null)
            {
                ActiveCar.Impound();
                ActiveCar = null;
            }

            if (barrierArm != null)
                barrierArm.localRotation = BarrierOpenRotation;

            var result = new ShiftResult
            {
                carsHandled = m_Handled,
                carsCorrect = m_Correct,
                carsWrong = m_Wrong,
                cleanReleased = m_CleanReleased,
                carsDetained = m_Detained,
                violatorsReleased = m_ViolatorsReleased,
                innocentDetained = m_InnocentDetained,
                bribesTaken = m_Bribes,
                bribeMoney = m_BribeMoney,
                money = m_Money,
                carsPlanned = carsPerShift,
                seconds = Time.time - m_ShiftStart,
            };

            if (summaryRoot != null)
                summaryRoot.SetActive(true);

            if (summaryText != null)
                summaryText.text = FormatSummary(result);

            if (summaryDetainedText != null)
                summaryDetainedText.text = result.carsDetained.ToString();

            if (summaryErrorsText != null)
                summaryErrorsText.text = result.carsWrong.ToString();

            if (summaryBribesText != null)
                summaryBribesText.text = BribesBoxText(result);

            if (summaryVerdictText != null)
                summaryVerdictText.text = summaryCommentText != null ? VerdictTitle(result) : Verdict(result);

            if (summaryCommentText != null)
                summaryCommentText.text = SummaryComment(result);

            if (startRoot != null)
                startRoot.SetActive(false);

            if (wantedPlateText != null)
                wantedPlateText.text = "\u0421\u041C\u0415\u041D\u0410 \u0417\u0410\u041A\u041E\u041D\u0427\u0415\u041D\u0410";

            if (statusText != null)
                statusText.text = "";

            if (breathalyzer != null)
                breathalyzer.ResetDisplay();
        }

        /// <summary>Plain ASCII thousands separator: TMP fonts often lack the NBSP that "N0" emits.</summary>
        static string FormatRub(int value)
        {
            var s = Mathf.Abs(value).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
            return value < 0 ? "-" + s : s;
        }

        /// <summary>Russian shift report, also used by the Phase 3 summary board.</summary>
        public static string FormatSummary(ShiftResult result)
        {
            var minutes = Mathf.FloorToInt(result.seconds / 60f);
            var seconds = Mathf.FloorToInt(result.seconds % 60f);

            var sb = new System.Text.StringBuilder(320);
            sb.AppendLine("ИТОГИ СМЕНЫ");
            sb.AppendLine();
            sb.Append("Осмотрено машин: ").AppendLine(result.carsHandled.ToString());
            sb.Append("Задержано: ").AppendLine(result.carsDetained.ToString());
            sb.Append("Верных решений: ").Append(result.carsCorrect).Append(" (").Append(result.AccuracyPercent).AppendLine("%)");
            sb.Append("Ошибок: ").AppendLine(result.carsWrong.ToString());
            sb.Append("  пропущено нарушителей: ").AppendLine(result.violatorsReleased.ToString());
            sb.Append("  задержано невиновных: ").AppendLine(result.innocentDetained.ToString());
            sb.Append("Взяток (₽): ").Append(result.bribesTaken).Append(" шт. / ").Append(FormatRub(result.bribeMoney)).AppendLine(" ₽");
            sb.Append("Итого в кармане: ").Append(FormatRub(result.money)).AppendLine(" ₽");
            sb.Append("Время: ").Append(minutes.ToString("00")).Append(":").AppendLine(seconds.ToString("00"));
            sb.AppendLine();
            sb.Append("ВЕРДИКТ: ").AppendLine(Verdict(result));
            return sb.ToString();
        }

        /// <summary>Funny one-line verdict for the summary board.</summary>
        public static string Verdict(ShiftResult result)
        {
            if (result.carsHandled == 0)
                return "Проспал всю смену в будке. Чай остыл.";
            if (result.bribesTaken >= 2)
                return "Купил дачу. Служебное расследование уже едет.";
            if (result.bribesTaken == 1)
                return "Немного испачкал погоны. Начальство «не заметило».";
            if (result.AccuracyPercent >= 100)
                return "Гроза трассы! Портрет на доску почёта.";
            if (result.AccuracyPercent >= 80)
                return "Образцовый инспектор. Премия - банка огурцов.";
            if (result.AccuracyPercent >= 50)
                return "Сойдёт. Полосатая палочка вами довольна.";
            return "Переведён регулировать движение у коровника.";
        }

        /// <summary>Short rank for the boxed verdict field; the funny remark goes to the comment line.</summary>
        public static string VerdictTitle(ShiftResult result)
        {
            if (result.carsHandled == 0) return "СОНЯ";
            if (result.bribesTaken >= 2) return "ПОД СЛЕДСТВИЕМ";
            if (result.bribesTaken == 1) return "НА ЗАМЕТКЕ";
            if (result.AccuracyPercent >= 100) return "ГРОЗА ТРАССЫ";
            if (result.AccuracyPercent >= 80) return "СТАРШИЙ ИНСПЕКТОР";
            if (result.AccuracyPercent >= 50) return "ИНСПЕКТОР";
            return "СТАЖЁР";
        }

        /// <summary>"0" or "2 (10 000 ₽)" for the bribes box.</summary>
        public static string BribesBoxText(ShiftResult result)
        {
            return result.bribesTaken > 0
                ? result.bribesTaken + " (" + FormatRub(result.bribeMoney) + " ₽)"
                : "0";
        }

        /// <summary>Gold remark line + smaller grey breakdown line (TMP rich text).</summary>
        public static string SummaryComment(ShiftResult result)
        {
            var planned = result.carsPlanned > 0 ? result.carsPlanned : result.carsHandled;
            return "<color=#FFE08A>" + Verdict(result) + "</color>\n" +
                   "<size=78%><color=#D8DCE4>Проверено: " + result.carsHandled + "/" + planned +
                   " · Невиновных задержано: " + result.innocentDetained +
                   " · Нарушителей ушло: " + result.violatorsReleased + "</color></size>";
        }


        // ------------------------------------------------------------------- UI

        void UpdateWantedBoard()
        {
            if (wantedPlateText != null)
                wantedPlateText.text = string.IsNullOrEmpty(m_WantedPlate) ? "ОРИЕНТИРОВКИ НЕТ" : m_WantedPlate;

            if (wantedCrimeText != null)
                wantedCrimeText.text = string.IsNullOrEmpty(m_WantedCrime) ? "НАРУШЕНИЙ НЕТ" : m_WantedCrime;

            // The poster is picked in PickWantedPoster() so the passport can name its suspect;
            // this only paints it.
            if (wantedBoardImage != null && wantedPosters != null && wantedPosters.Length > 0 && m_PosterIndex >= 0)
                wantedBoardImage.sprite = wantedPosters[m_PosterIndex];
        }

        void UpdateStatus()
        {
            if (statusText == null)
                return;

            if (Time.time < m_HintUntil)
                return;

            var remaining = HasTimeLimit ? Mathf.Max(0f, shiftSeconds - (Time.time - m_ShiftStart)) : 0f;
            var remainingSeconds = HasTimeLimit ? Mathf.CeilToInt(remaining) : -2;
            var carNumber = Mathf.Clamp(m_Handled + 1, 1, carsPerShift);

            // Rebuilt only when a displayed value actually changes; this runs every frame
            // otherwise and string allocation is the expensive part on Quest.
            if (remainingSeconds == m_LastStatusSeconds && carNumber == m_LastStatusCars && m_Money == m_LastStatusMoney)
                return;

            m_LastStatusSeconds = remainingSeconds;
            m_LastStatusCars = carNumber;
            m_LastStatusMoney = m_Money;

            var timer = HasTimeLimit
                ? (remainingSeconds / 60).ToString("00") + ":" + (remainingSeconds % 60).ToString("00")
                : "\u221E";
            statusText.text = "Машина " + carNumber + "/" + carsPerShift +
                              "   " + timer +
                              "   " + FormatRub(m_Money) + " ₽";
        }

        // --------------------------------------------------------------- beacon

        void FlashBeacon()
        {
            if (beaconLight == null)
                return;

            if (m_BeaconRoutine != null)
                StopCoroutine(m_BeaconRoutine);

            m_BeaconRoutine = StartCoroutine(BeaconRoutine());
        }

        IEnumerator BeaconRoutine()
        {
            SetBeacon(true);
            var t = 0f;
            while (t < beaconFlashSeconds)
            {
                var red = Mathf.Repeat(t, beaconPeriod * 2f) < beaconPeriod;
                beaconLight.color = red ? new Color(1f, 0.1f, 0.08f) : new Color(0.15f, 0.3f, 1f);
                t += Time.deltaTime;
                yield return null;
            }

            SetBeacon(false);
            m_BeaconRoutine = null;
        }

        void SetBeacon(bool on)
        {
            if (beaconLight == null)
                return;

            beaconLight.shadows = LightShadows.None;
            beaconLight.intensity = on ? beaconIntensity : 0f;
            beaconLight.enabled = on;
        }
    }
}
