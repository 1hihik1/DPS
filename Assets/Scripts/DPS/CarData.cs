using System;
using UnityEngine;

namespace DPS
{
    /// <summary>Shift mode: Calm = fewer violators, patient drivers; Hard = rush hour.</summary>
    public enum ShiftDifficulty
    {
        Calm,
        Normal,
        Hard,
    }

    /// <summary>One breathalyzer reading produced for a driver.</summary>
    [Serializable]
    public struct BreathResult
    {
        public bool isDrunk;
        public float ppm;

        public string Display => isDrunk ? ppm.ToString("0.00") + " \u2030" : "0.00 \u2030";
    }

    /// <summary>
    /// Immutable-per-spawn description of one car: appearance, plate and the offences the player
    /// must catch. Created by <see cref="ShiftManager"/> so the wanted board and the car agree.
    /// </summary>
    [Serializable]
    public class CarData
    {
        public string plate;
        public Color bodyColor = Color.gray;

        public bool isDrunk;
        public bool offersBribe;
        public bool hasContraband;
        public string contrabandLabel = "\u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u0410";

        /// <summary>True when this plate appears on the wanted board.</summary>
        public bool isWanted;

        public string crimeDescription = "\u041D\u0410\u0420\u0423\u0428\u0415\u041D\u0418\u0419 \u041D\u0415\u0422";

        public string driverLine = "\u0414\u043E\u0431\u0440\u044B\u0439 \u0432\u0435\u0447\u0435\u0440, \u043A\u043E\u043C\u0430\u043D\u0434\u0438\u0440.";

        /// <summary>Rolled once so the breathalyzer reads the same value every time it is used.</summary>
        public BreathResult breath;

        // ---------------------------------------------------------------- passport

        /// <summary>Owner as printed on the passport spread: «Фамилия Имя Отчество».</summary>
        public string passportFullName = "Иванов Иван Иванович";
        public string passportBirthDate = "01.01.1990";

        /// <summary>Issue date printed on the «Дата регистрации» line of the facing page.</summary>
        public string passportIssueDate = "12.04.2021";

        public string passportExpiryDate = "01.01.2030";
        public string passportCity = "Саратов";

        /// <summary>Series, number and booklet code exactly as printed under «ПАСПОРТ».</summary>
        public string passportSeries = "45 18 № 739204";

        /// <summary>True when the document itself is the offence: expired, absurd or a wanted suspect.</summary>
        public bool hasInvalidPassport;

        /// <summary>Short label shown when the passport is the only reason to detain.</summary>
        public string passportReason = "ПАСПОРТ";

        public string PassportSurname => PassportPart(0);
        public string PassportGivenName => PassportPart(1);
        public string PassportPatronymic => PassportPart(2);

        string PassportPart(int index)
        {
            var parts = (passportFullName ?? string.Empty).Split(' ');
            return index < parts.Length ? parts[index] : string.Empty;
        }

        /// <summary>A car is a violator if any offence is present.</summary>
        public bool HasViolation => isDrunk || isWanted || hasContraband || hasInvalidPassport;

        /// <summary>Why the car should be detained, for the HUD and summary.</summary>
        public string ViolationSummary
        {
            get
            {
                if (isWanted) return crimeDescription;
                if (hasContraband) return "\u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u0410";
                if (isDrunk) return "\u0410\u041B\u041A\u041E\u0413\u041E\u041B\u042C";
                if (hasInvalidPassport) return passportReason;
                return "\u041D\u0410\u0420\u0423\u0428\u0415\u041D\u0418\u0419 \u041D\u0415\u0422";
            }
        }

        /// <summary>
        /// Builds a random car. Pass <paramref name="isWantedCar"/> true for exactly one car in a
        /// shift, together with the plate shown on the wanted board.
        /// </summary>
        public static CarData Create(int index, bool isWantedCar, string wantedPlate, System.Random rng)
            => Create(index, isWantedCar, wantedPlate, rng, ShiftDifficulty.Normal);

        /// <summary>Same as above with violation/contraband/bribe odds scaled by difficulty.</summary>
        public static CarData Create(int index, bool isWantedCar, string wantedPlate, System.Random rng, ShiftDifficulty difficulty)
            => Create(index, isWantedCar, wantedPlate, rng, difficulty, null);

        /// <summary>
        /// Full overload. <paramref name="wantedSurname"/> is the suspect printed on the shift's
        /// wanted poster, so the wanted car's passport always names the man the board is hunting.
        /// </summary>
        public static CarData Create(int index, bool isWantedCar, string wantedPlate, System.Random rng,
                                     ShiftDifficulty difficulty, string wantedSurname)
        {
            var k = difficulty == ShiftDifficulty.Calm ? 0.6 : difficulty == ShiftDifficulty.Hard ? 1.35 : 1.0;
            var data = new CarData
            {
                plate = isWantedCar && !string.IsNullOrEmpty(wantedPlate) ? wantedPlate : NewPlate(rng),
                bodyColor = RandomBodyColor(rng),
                isWanted = isWantedCar,
            };

            // Never let the shift consist only of violators: slot 1 is always a clean car when it
            // is not the wanted one, so "let him pass" is sometimes the right call.
            var mustBeClean = !isWantedCar && index == 1;

            data.isDrunk = !mustBeClean && rng.NextDouble() < 0.45 * k;
            data.hasContraband = !mustBeClean && !isWantedCar && rng.NextDouble() < 0.35 * k;

            // The passport is its own offence, so a sober car with a borrowed document is still a
            // detention. Rolled before offersBribe: a buck is only offered when there is something
            // to cover up.
            data.hasInvalidPassport = !mustBeClean && !isWantedCar && rng.NextDouble() < 0.25 * k;

            data.offersBribe = (data.HasViolation || rng.NextDouble() < 0.2 * k) && rng.NextDouble() < System.Math.Min(0.8, 0.5 * k);

            if (data.isWanted)
                data.crimeDescription = RandomCrime(rng);
            else if (data.hasContraband)
                data.crimeDescription = "\u041F\u0415\u0420\u0415\u0412\u041E\u0417\u041A\u0410 \u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u042B";

            data.contrabandLabel = RandomContraband(rng);
            data.AssignPassport(rng, wantedSurname);
            data.driverLine = RandomDriverLine(rng, data);
            data.breath = data.isDrunk
                ? new BreathResult { isDrunk = true, ppm = 1.2f + (float)rng.NextDouble() * 1.6f }
                : new BreathResult { isDrunk = false, ppm = 0f };

            return data;
        }

        // ------------------------------------------------------------- passport

        /// <summary>Surnames drawn on the four wanted posters, indexed like <c>ShiftManager.wantedPosters</c>.</summary>
        public static readonly string[] WantedSurnames = { "Петров", "Сидоров", "Кузнецов", "Федоров" };

        static readonly string[] WantedFirstNames = { "Григорий", "Василий", "Иван", "Дмитрий" };

        static readonly string[] WantedPatronymics = { "Алексеевич", "Павлович", "Сергеевич", "Александрович" };

        /// <summary>Law-abiding surnames: none of them appears on the wanted board.</summary>
        static readonly string[] CleanSurnames =
        {
            "Смирнов", "Волков", "Морозов", "Новиков", "Егоров", "Павлов", "Романов", "Захаров",
            "Беляев", "Титов", "Гусев", "Крылов", "Никитин", "Орлов", "Тарасов", "Фомин",
        };

        static readonly string[] GivenNames =
        {
            "Александр", "Сергей", "Андрей", "Максим", "Артём", "Денис", "Роман", "Виталий",
            "Олег", "Игорь", "Павел", "Кирилл", "Вадим", "Евгений", "Никита", "Юрий",
        };

        static readonly string[] Patronymics =
        {
            "Александрович", "Сергеевич", "Андреевич", "Викторович", "Николаевич", "Олегович",
            "Петрович", "Иванович", "Дмитриевич", "Михайлович", "Валерьевич", "Юрьевич",
        };

        static readonly string[] Cities =
        {
            "г. Саратов", "г. Казань", "г. Омск", "г. Тверь", "г. Воронеж", "г. Пермь",
            "г. Уфа", "г. Тула", "г. Ижевск", "г. Барнаул", "г. Ярославль", "г. Иркутск",
        };

        /// <summary>
        /// Fills the passport fields. Three separate reasons make a document invalid, and each one
        /// is visible on the spread without any other tool: an expiry date in the past, a date that
        /// never existed, or the face of the man on the wanted board.
        /// </summary>
        void AssignPassport(System.Random rng, string wantedSurname)
        {
            AssignPassportFields(rng, wantedSurname);

            // A booklet is valid for ten years, so the issue date is always computable from the
            // expiry. That keeps the two printed dates consistent even on the absurd forgeries.
            passportIssueDate = TenYearsBefore(passportExpiryDate);
        }

        void AssignPassportFields(System.Random rng, string wantedSurname)
        {
            var wantedIndex = System.Array.IndexOf(WantedSurnames, wantedSurname);
            if (wantedIndex < 0)
                wantedIndex = rng.Next(WantedSurnames.Length);

            if (isWanted)
            {
                // The board's man drives the board's car: the passport has to agree with the poster.
                passportFullName = WantedSurnames[wantedIndex] + " " + WantedFirstNames[wantedIndex] + " " +
                                   WantedPatronymics[wantedIndex];
                passportBirthDate = RandomDate(rng, 1972, 2003);
                passportExpiryDate = RandomDate(rng, 2028, 2035);
                passportCity = Cities[rng.Next(Cities.Length)];
                passportSeries = NewPassportSeries(rng);
                passportReason = "В РОЗЫСКЕ";
                return;
            }

            if (!hasInvalidPassport)
            {
                passportFullName = CleanSurnames[rng.Next(CleanSurnames.Length)] + " " + GivenNames[rng.Next(GivenNames.Length)] +
                                   " " + Patronymics[rng.Next(Patronymics.Length)];
                passportBirthDate = RandomDate(rng, 1972, 2003);
                passportExpiryDate = RandomDate(rng, 2028, 2035);
                passportCity = Cities[rng.Next(Cities.Length)];
                passportSeries = NewPassportSeries(rng);
                return;
            }

            switch (rng.Next(3))
            {
                case 0: // Expired years ago.
                    passportFullName = CleanSurnames[rng.Next(CleanSurnames.Length)] + " " + GivenNames[rng.Next(GivenNames.Length)] +
                                       " " + Patronymics[rng.Next(Patronymics.Length)];
                    passportBirthDate = RandomDate(rng, 1972, 2003);
                    passportExpiryDate = "14.05.2019";
                    passportCity = Cities[rng.Next(Cities.Length)];
                    passportSeries = NewPassportSeries(rng);
                    passportReason = "ПАСПОРТ ПРОСРОЧЕН";
                    break;

                case 1: // A document that could never have been issued.
                    passportFullName = "Анонимус А.А.";
                    passportBirthDate = "31.02.1899";
                    passportExpiryDate = "01.01.2031";
                    passportCity = rng.Next(2) == 0 ? "г. Готэм" : "г. Атлантида";
                    passportSeries = "00 00 № 000000";
                    passportReason = "ПАСПОРТ ПОДДЕЛЬНЫЙ";
                    break;

                default: // Somebody else's document: the man from the wanted board.
                    passportFullName = WantedSurnames[wantedIndex] + " " + WantedFirstNames[wantedIndex] + " " +
                                       WantedPatronymics[wantedIndex];
                    passportBirthDate = RandomDate(rng, 1972, 2003);
                    passportExpiryDate = RandomDate(rng, 2028, 2035);
                    passportCity = Cities[rng.Next(Cities.Length)];
                    passportSeries = NewPassportSeries(rng);
                    passportReason = "ПАСПОРТ ЧУЖОЙ";
                    break;
            }
        }

        /// <summary>Real booklet number: <c>45 18 № 739204</c>.</summary>
        static string NewPassportSeries(System.Random rng)
        {
            var region = 10 + rng.Next(80);
            var year = 10 + rng.Next(24);
            var number = rng.Next(100000, 999999);
            return region.ToString("00") + " " + year.ToString("00") + " \u2116 " + number;
        }

        /// <summary>Same day and month, ten years earlier: the issue date implied by the expiry.</summary>
        static string TenYearsBefore(string date)
        {
            System.DateTime parsed;
            if (!System.DateTime.TryParseExact(date, "dd.MM.yyyy",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out parsed))
                return date;

            var issued = parsed.AddYears(-10);
            return issued.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>A plausible <c>dd.MM.yyyy</c> inside the given year span.</summary>
        static string RandomDate(System.Random rng, int minYear, int maxYear)
        {
            var year = rng.Next(minYear, maxYear + 1);
            var month = rng.Next(1, 13);
            var day = rng.Next(1, System.DateTime.DaysInMonth(year, month) + 1);
            return day.ToString("00") + "." + month.ToString("00") + "." + year;
        }

        static readonly string[] PlateLetters = { "\u0410", "\u0412", "\u0415", "\u041A", "\u041C", "\u041D", "\u041E", "\u0420", "\u0421", "\u0422", "\u0423", "\u0425" };

        static readonly string[] PlateRegions = { "77", "50", "99", "177", "199", "777" };

        static readonly Color[] BodyColors =
        {
            new Color(0.55f, 0.56f, 0.58f), // silver
            new Color(0.06f, 0.07f, 0.09f), // black
            new Color(0.45f, 0.05f, 0.06f), // dark red
            new Color(0.05f, 0.14f, 0.32f), // navy
            new Color(0.30f, 0.30f, 0.28f), // grey-green
        };

        /// <summary>A fresh plate in the Russian <c>A777AA 77</c> layout.</summary>
        public static string NewPlate(System.Random rng)
        {
            // Russian layout: A777AA 77
            var letter1 = PlateLetters[rng.Next(PlateLetters.Length)];
            var letter2 = PlateLetters[rng.Next(PlateLetters.Length)];
            var letter3 = PlateLetters[rng.Next(PlateLetters.Length)];
            var digits = rng.Next(0, 1000).ToString("000");
            var region = PlateRegions[rng.Next(PlateRegions.Length)];
            return letter1 + digits + letter2 + letter3 + " " + region;
        }

        static Color RandomBodyColor(System.Random rng) => BodyColors[rng.Next(BodyColors.Length)];

        static readonly string[] Crimes =
        {
            "\u0423\u0413\u041E\u041D \u0422\u0420\u0410\u041D\u0421\u041F\u041E\u0420\u0422\u0410",
            "\u041F\u041E\u0414\u0414\u0415\u041B\u041A\u0410 \u041D\u041E\u041C\u0415\u0420\u041E\u0412",
            "\u0421\u041A\u0420\u042B\u0422\u0418\u0415 \u0421 \u041C\u0415\u0421\u0422\u0410 \u0414\u0422\u041F",
            "\u041D\u0415\u0423\u041F\u041B\u0410\u0422\u0410 \u0428\u0422\u0420\u0410\u0424\u041E\u0412",
        };

        static readonly string[] Contraband =
        {
            "\u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u0410: \u041E\u0420\u0423\u0416\u0418\u0415",
            "\u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u0410: \u0420\u0423\u0427\u041D\u041E\u0419 \u041C\u0415\u0414\u0412\u0415\u0414\u042C",
            "\u041A\u041E\u041D\u0422\u0420\u0410\u0411\u0410\u041D\u0414\u0410: \u041A\u0410\u0420\u0422\u041E\u0428\u041A\u0410 \u041D\u0415\u041B\u0415\u0413\u0410\u041B\u042C\u041D\u0410\u042F",
        };

        static readonly string[] DriverLines =
        {
            "\u0414\u043E\u0431\u0440\u044B\u0439 \u0432\u0435\u0447\u0435\u0440, \u043A\u043E\u043C\u0430\u043D\u0434\u0438\u0440.",
            "\u0427\u0442\u043E \u0441\u043B\u0443\u0447\u0438\u043B\u043E\u0441\u044C? \u042F \u0442\u043E\u0440\u043E\u043F\u043B\u044E\u0441\u044C!",
            "\u042F \u043D\u0438\u0447\u0435\u0433\u043E \u043D\u0435 \u043D\u0430\u0440\u0443\u0448\u0430\u043B.",
            "\u0412\u0441\u0451 \u0432 \u043F\u043E\u0440\u044F\u0434\u043A\u0435, \u043F\u0440\u043E\u0432\u0435\u0440\u044F\u0439\u0442\u0435.",
        };

        static readonly string[] BribeLines =
        {
            "\u041A\u043E\u043C\u0430\u043D\u0434\u0438\u0440, \u0434\u0430\u0432\u0430\u0439 \u0434\u043E\u0433\u043E\u0432\u043E\u0440\u0438\u043C\u0441\u044F...",
            "\u041C\u043E\u0436\u0435\u0442, \u0440\u0435\u0448\u0438\u043C \u043D\u0430 \u043C\u0435\u0441\u0442\u0435?",
        };

        static string RandomCrime(System.Random rng) => Crimes[rng.Next(Crimes.Length)];

        static string RandomContraband(System.Random rng) => Contraband[rng.Next(Contraband.Length)];

        // Extra excuses from Assets/Art/Text/driver_lines.txt (UTF-8). Kept as real Cyrillic; font covers all glyphs.
        public static readonly string[] DriverLinesPack =
        {
            "Я вроде бы ничего не нарушал",
            "А что случилось, я тороплюсь вообще то!",
            "Все в порядке, проверяйте",
            "Командир, а может ну это самое договоримся",
            "Да документы есть, желания показывать нет",
            "Давай быстрее, я опаздываю, я не люблю ждать",
            "Я не нарушал, просто я немножечко шалю",
            "Нет, это пиво не моё, я его нашел!",
            "Начальник, ну очень в туалет хочу, давай побыстрее",
            "Мне это подкинули, отвечаю, я таким не занимаюсь",
            "А че тебе слабо раз на раз выйти",
            "Гвоздя и жезла, товарищ полицейский",
            "Только пожалуйста, не звоните моей маме",
            "Братан, это называется челлендж",
            "Денег нет, ща спою",
            "Товарищ полицейский, я опаздываю, у меня экзамен в ГАИ",
            "Я я я здесь не причём, я не в курсе, ребят",
            "Это прескорбно",
            "Понять и простить",
            "Начальника, зачем ругаешься",
            "Начальника зачем ругаешься 2",
            "Нашальника гамно",
        };

        static string RandomDriverLine(System.Random rng, CarData data)
        {
            if (data.isDrunk)
                return "\u042F \u0441\u043E\u0432\u0441\u0435\u043C \u0447\u0443\u0442\u044C-\u0447\u0443\u0442\u044C, \u0447\u0435\u0441\u0442\u043D\u043E!";

            if (data.offersBribe)
                return BribeLines[rng.Next(BribeLines.Length)];

            var total = DriverLines.Length + DriverLinesPack.Length;
            var idx = rng.Next(total);
            return idx < DriverLines.Length ? DriverLines[idx] : DriverLinesPack[idx - DriverLines.Length];
        }
    }
}
