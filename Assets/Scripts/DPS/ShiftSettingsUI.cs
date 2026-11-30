using TMPro;
using UnityEngine;

namespace DPS
{
    /// <summary>
    /// «Настройка смены» board: &lt; / &gt; buttons cycle shift duration, car count and difficulty
    /// presets on <see cref="ShiftManager"/>. The panel is shown only between shifts (next to the
    /// start or summary board) and hidden while a shift is running.
    /// </summary>
    public class ShiftSettingsUI : MonoBehaviour
    {
        [SerializeField] ShiftManager shiftManager;

        [Tooltip("Panel root toggled with the shift state. Keep this script on an always-active parent.")]
        [SerializeField] GameObject panelRoot;

        [SerializeField] TMP_Text durationValue;
        [SerializeField] TMP_Text carsValue;
        [SerializeField] TMP_Text difficultyValue;

        [Tooltip("Optional start-board intro line; its car count follows the setting.")]
        [SerializeField] TMP_Text introText;

        static readonly string[] DifficultyNames = { "СПОКОЙНО", "ОБЫЧНО", "АВРАЛ" };

        bool m_WasRunning = true;

        ShiftManager Manager => shiftManager != null ? shiftManager : (shiftManager = ShiftManager.Instance);

        void Start()
        {
            Refresh();
        }

        void Update()
        {
            var running = Manager != null && Manager.IsRunning;
            if (running == m_WasRunning)
                return;

            m_WasRunning = running;
            if (panelRoot != null)
                panelRoot.SetActive(!running);

            if (!running)
                Refresh();
        }

        public void NextDuration() => StepDuration(1);
        public void PrevDuration() => StepDuration(-1);
        public void NextCars() => StepCars(1);
        public void PrevCars() => StepCars(-1);
        public void NextDifficulty() => StepDifficulty(1);
        public void PrevDifficulty() => StepDifficulty(-1);

        void StepDuration(int dir)
        {
            var m = Manager;
            if (m == null || m.IsRunning)
                return;

            var presets = ShiftManager.DurationPresets;
            var i = Step(IndexOf(presets, m.shiftDurationSeconds), dir, presets.Length);
            m.Configure(presets[i], m.CarsPerShift, m.Difficulty);
            Refresh();
        }

        void StepCars(int dir)
        {
            var m = Manager;
            if (m == null || m.IsRunning)
                return;

            var presets = ShiftManager.CarPresets;
            var current = System.Array.IndexOf(presets, m.CarsPerShift);
            var i = Step(current < 0 ? 1 : current, dir, presets.Length);
            m.Configure(m.shiftDurationSeconds, presets[i], m.Difficulty);
            Refresh();
        }

        void StepDifficulty(int dir)
        {
            var m = Manager;
            if (m == null || m.IsRunning)
                return;

            var i = Step((int)m.Difficulty, dir, DifficultyNames.Length);
            m.Configure(m.shiftDurationSeconds, m.CarsPerShift, (ShiftDifficulty)i);
            Refresh();
        }

        static int Step(int index, int dir, int count) => ((index + dir) % count + count) % count;

        static int IndexOf(float[] presets, float value)
        {
            for (var i = 0; i < presets.Length; i++)
                if (Mathf.Approximately(presets[i], value))
                    return i;
            return 1;
        }

        /// <summary>Redraws all value labels from the manager.</summary>
        public void Refresh()
        {
            var m = Manager;
            if (m == null)
                return;

            if (durationValue != null)
                durationValue.text = ShiftManager.FormatDuration(m.shiftDurationSeconds);

            if (carsValue != null)
                carsValue.text = m.CarsPerShift.ToString();

            if (difficultyValue != null)
                difficultyValue.text = DifficultyNames[Mathf.Clamp((int)m.Difficulty, 0, DifficultyNames.Length - 1)];

            if (introText != null)
            {
                var n = m.CarsPerShift;
                var word = n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? " машины" : " машин";
                introText.text = "Останови " + n + word + " и проверь водителей.\nВзятки не брать! (Наверное.)";
            }
        }
    }
}
