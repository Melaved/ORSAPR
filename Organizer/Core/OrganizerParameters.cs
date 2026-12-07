namespace Core
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>Размеры органайзера в миллиметрах и правила совместимости секций.</summary>
    public sealed class OrganizerParameters
    {
        private const double LowerLength = 200;
        private const double UpperLength = 500;
        private const double LowerSectionWidth = 30;
        private const double UpperSectionWidth = 100;
        private const int MinSections = 2;
        private const int MaxSections = 6;

        /// <summary>Наружная длина L.</summary>
        public double Length { get; set; } = 300;

        /// <summary>Наружная ширина W.</summary>
        public double Width { get; set; } = 160;

        /// <summary>Наружная высота H.</summary>
        public double Height { get; set; } = 100;

        /// <summary>Толщина T основания, стенок и перегородок.</summary>
        public double Thickness { get; set; } = 5;

        /// <summary>Количество секций N.</summary>
        public int SectionCount { get; set; } = 4;

        /// <summary>Внутренняя ширина S каждой из первых N−1 секций.</summary>
        public double SectionWidth { get; set; } = 68.75;

        /// <summary>Нижняя допустимая граница L при текущих N, S и T.</summary>
        public double MinLength => HasValidSectionCount
            ? Math.Max(LowerLength, (SectionCount * SectionWidth) + WallsLength)
            : double.NaN;

        /// <summary>Верхняя допустимая граница L при текущих N, S и T.</summary>
        public double MaxLength => HasValidSectionCount
            ? Math.Min(
                UpperLength,
                ((SectionCount - 1) * SectionWidth) + WallsLength + UpperSectionWidth)
            : double.NaN;

        /// <summary>Нижняя допустимая граница S при текущих L, N и T.</summary>
        public double MinSectionWidth => HasValidSectionCount
            ? Math.Max(
                LowerSectionWidth,
                (Length - WallsLength - UpperSectionWidth) / (SectionCount - 1))
            : double.NaN;

        /// <summary>Верхняя допустимая граница S при текущих L, N и T.</summary>
        public double MaxSectionWidth => HasValidSectionCount
            ? Math.Min(UpperSectionWidth, (Length - WallsLength) / SectionCount)
            : double.NaN;

        /// <summary>Показывает, можно ли использовать число секций в формулах диапазонов.</summary>
        private bool HasValidSectionCount =>
            SectionCount >= MinSections && SectionCount <= MaxSections;

        /// <summary>
        /// Суммарная толщина двух торцевых стенок и N−1 перегородок вдоль длины корпуса.
        /// </summary>
        private double WallsLength => (SectionCount + 1) * Thickness;

        /// <summary>Проверяет пределы размеров и внутреннюю ширину последней секции.</summary>
        /// <remarks>
        /// Первые N−1 секций имеют ширину S. Остаток внутренней длины образует последнюю секцию. Её
        /// ширина должна быть от S до 100 мм включительно. При нарушении этого условия сообщение
        /// относится и к L, и к S.
        /// </remarks>
        /// <returns>
        /// Словарь сообщений по обозначениям из ТЗ. Для допустимого набора словарь пуст.
        /// </returns>
        public Dictionary<string, string> Validate()
        {
            var errors = new Dictionary<string, string>();
            CheckRange(errors, "L", Length, LowerLength, UpperLength);
            CheckRange(errors, "W", Width, 100, 250);
            CheckRange(errors, "H", Height, 50, 150);
            CheckRange(errors, "T", Thickness, 3, 10);
            CheckRange(errors, "S", SectionWidth, LowerSectionWidth, UpperSectionWidth);
            if (!HasValidSectionCount)
            {
                errors["N"] = "N: количество секций должно быть от 2 до 6.";
            }

            // Проверка геометрии имеет смысл, когда известны допустимые L, N, T и S.
            if (errors.ContainsKey("L") || errors.ContainsKey("N")
                || errors.ContainsKey("T") || errors.ContainsKey("S"))
            {
                return errors;
            }

            double lastWidth = Length - WallsLength - ((SectionCount - 1) * SectionWidth);

            // Компенсируем только погрешность double у точной границы, не округляя размеры.
            double tolerance = 4 * (Math.BitIncrement(Length) - Length);
            string? problem = null;
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            if (lastWidth < SectionWidth - tolerance)
            {
                problem = string.Format(
                    culture,
                    "При L = {0} мм и S = {1} мм ширина последней секции — {2:G15} мм. "
                        + "Требуется не менее {1} мм.",
                    Length,
                    SectionWidth,
                    lastWidth);
            }
            else if (lastWidth > UpperSectionWidth + tolerance)
            {
                problem = string.Format(
                    culture,
                    "При L = {0} мм и S = {1} мм ширина последней секции — {2:G15} мм. " 
                        + "Требуется не более {3} мм.",
                    Length,
                    SectionWidth,
                    lastWidth,
                    UpperSectionWidth);
            }

            if (problem != null)
            {
                if (MinSectionWidth > MaxSectionWidth + tolerance)
                {
                    problem += " При текущих L, N и T допустимых значений S нет.";
                }

                if (MinLength > MaxLength + tolerance)
                {
                    problem += " При текущих S, N и T допустимых значений L нет.";
                }

                errors["L"] = problem;
                errors["S"] = problem;
            }

            return errors;
        }

        /// <summary>
        /// Записывает ошибку, если размер выходит за границы или имеет значение NaN.
        /// </summary>
        /// <param name="errors">Словарь ошибок текущей проверки.</param>
        /// <param name="symbol">Обозначение размера из ТЗ.</param>
        /// <param name="value">Проверяемый размер в миллиметрах.</param>
        /// <param name="lower">Нижняя допустимая граница включительно.</param>
        /// <param name="upper">Верхняя допустимая граница включительно.</param>
        private static void CheckRange(
            Dictionary<string, string> errors,
            string symbol,
            double value,
            double lower,
            double upper)
        {
            if (!(value >= lower && value <= upper))
            {
                errors[symbol] = $"{symbol}: введите число от {lower} до {upper} мм.";
            }
        }
    }
}
