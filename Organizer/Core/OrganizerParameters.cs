namespace Core
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Размеры корпуса и правила размещения перегородок. Все размеры в мм.
    /// </summary>
    public sealed class OrganizerParameters
    {
        /// <summary>Минимальная наружная ширина корпуса, мм.</summary>
        public const int MinWidth = 100;

        /// <summary>Максимальная наружная ширина корпуса, мм.</summary>
        public const int MaxWidth = 250;

        /// <summary>Минимальная наружная высота корпуса, мм.</summary>
        public const int MinHeight = 50;

        /// <summary>Максимальная наружная высота корпуса, мм.</summary>
        public const int MaxHeight = 150;

        /// <summary>Минимальная толщина элементов, мм.</summary>
        public const int MinThickness = 3;

        /// <summary>Максимальная толщина элементов, мм.</summary>
        public const int MaxThickness = 10;

        /// <summary>Нижний предел длины корпуса без учёта секций.</summary>
        private const int LowerLength = 200;

        /// <summary>Верхний предел длины корпуса без учёта секций.</summary>
        private const int UpperLength = 500;

        /// <summary>Минимальное число секций в одном ряду.</summary>
        private const int MinSectionCount = 2;

        /// <summary>Максимальное число секций в одном ряду.</summary>
        private const int MaxSectionCount = 6;

        /// <summary>Минимальная внутренняя ширина секции, мм.</summary>
        public static int MinSectionWidth { get; } = 30;

        /// <summary>Максимальная внутренняя ширина секции, мм.</summary>
        public static int MaxSectionWidth { get; } = 100;

        /// <summary>Наружная длина L.</summary>
        public decimal Length { get; init; }

        /// <summary>Наружная ширина W.</summary>
        public decimal Width { get; init; }

        /// <summary>Наружная высота H.</summary>
        public decimal Height { get; init; }

        /// <summary>Толщина T основания, стенок и перегородок.</summary>
        public decimal Thickness { get; init; }

        /// <summary>Количество одинаковых секций N.</summary>
        public int SectionCount { get; init; }

        /// <summary>Номер разделяемой секции, начиная с единицы.</summary>
        public int? DividedSection { get; init; }

        /// <summary>
        /// Отступ от внутренней поверхности передней стенки до ближней
        /// грани поперечной перегородки.
        /// </summary>
        public decimal? DividerOffset { get; init; }

        /// <summary>Ширина каждой секции без усечения размера.</summary>
        public decimal? SectionWidth =>
            HasLayout && HasValidLength
                ? (Length - GetWallsLength(SectionCount)) / SectionCount
                : null;

        /// <summary>
        /// Допустимые длины корпуса с учётом количества и ширины секций.
        /// </summary>
        public (decimal Min, decimal Max)? LengthRange =>
            HasLayout ? GetLengthRange(SectionCount) : null;

        /// <summary>Минимальная длина при текущих N и T, мм.</summary>
        public decimal MinLength => LengthRange?.Min ?? LowerLength;

        /// <summary>Максимальная длина при текущих N и T, мм.</summary>
        public decimal MaxLength => LengthRange?.Max ?? UpperLength;

        /// <summary>
        /// Допустимые целые N при заданных L и T. Пока размеров нет,
        /// действует общий диапазон количества секций.
        /// </summary>
        public (int Min, int Max) SectionCountRange
        {
            get
            {
                if (!HasValidLength || !HasValidThickness)
                {
                    return (MinSectionCount, MaxSectionCount);
                }

                // С ростом N обе границы длины возрастают. Проверяем
                // те же границы, что и при валидации, без округления S.
                int min = MinSectionCount;
                int max = MaxSectionCount;
                for (int sectionCount = MinSectionCount;
                    sectionCount <= MaxSectionCount;
                    sectionCount++)
                {
                    var range = GetLengthRange(sectionCount);
                    if (Length > range.Max)
                    {
                        min = sectionCount + 1;
                    }

                    if (Length < range.Min)
                    {
                        max = sectionCount - 1;
                        break;
                    }
                }

                return (min, max);
            }
        }

        /// <summary>
        /// Из ширины корпуса вычитаются две стенки и сама перегородка.
        /// На границе задняя часть секции исчезнет, поэтому предел строгий.
        /// </summary>
        public decimal? DividerOffsetLimit =>
            HasValidThickness && Width is >= MinWidth and <= MaxWidth
                ? Width - (3 * Thickness)
                : null;

        /// <summary>Можно ли нумеровать секции от единицы до N.</summary>
        public bool HasValidSectionCount =>
            SectionCount is >= MinSectionCount and <= MaxSectionCount;

        /// <summary>Длина соответствует ограничениям корпуса.</summary>
        private bool HasValidLength =>
            Length is >= LowerLength and <= UpperLength;

        /// <summary>Толщину можно использовать в расчётах.</summary>
        private bool HasValidThickness =>
            Thickness is >= MinThickness and <= MaxThickness;

        /// <summary>Известны число секций и толщина всех стенок.</summary>
        private bool HasLayout => HasValidSectionCount && HasValidThickness;

        /// <summary>Проверяет размеры и их совместимость.</summary>
        /// <returns>Сообщения об ошибках по именам свойств модели.</returns>
        public Dictionary<string, string> Validate()
        {
            var errors = new Dictionary<string, string>();
            CheckRange(
                errors, nameof(Length), Length, MinLength, MaxLength, 'L');
            CheckRange(
                errors, nameof(Width), Width, MinWidth, MaxWidth, 'W');
            CheckRange(
                errors, nameof(Height), Height, MinHeight, MaxHeight, 'H');
            CheckRange(
                errors,
                nameof(Thickness),
                Thickness,
                MinThickness,
                MaxThickness,
                'T');

            if (!HasValidSectionCount)
            {
                var (min, max) = SectionCountRange;
                errors[nameof(SectionCount)] =
                    $"N: введите целое число от {min} до {max}.";
            }

            if (LengthRange is { } range && HasValidLength
                && (Length < range.Min || Length > range.Max))
            {
                string message = Length < range.Min
                    ? $"S меньше {MinSectionWidth} мм. Измените L, N или T."
                    : $"S больше {MaxSectionWidth} мм. Измените L, N или T.";
                errors[nameof(Length)] = message;
                errors[nameof(SectionCount)] = message;
            }

            if (DividedSection.HasValue || DividerOffset.HasValue)
            {
                ValidateDivider(errors);
            }

            return errors;
        }

        /// <summary>Вычисляет положение левой грани секции.</summary>
        /// <param name="section">Номер секции слева, от единицы.</param>
        /// <returns>Координата X в миллиметрах.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Секция отсутствует или размеры для расчёта не заданы.
        /// </exception>
        public decimal GetSectionStart(int section)
        {
            if (section < 1 || section > SectionCount
                || SectionWidth is not decimal width)
            {
                throw new ArgumentOutOfRangeException(nameof(section));
            }

            return Thickness + ((section - 1) * (width + Thickness));
        }

        /// <summary>
        /// Для проверенной модели возвращает контур поперечной перегородки.
        /// </summary>
        /// <returns>Угол и размеры или null без перегородки.</returns>
        public (decimal X, decimal Y, decimal Length, decimal Width)?
            GetDividerBounds()
        {
            if (DividedSection is not int section
                || DividerOffset is not decimal offset)
            {
                return null;
            }

            decimal x = GetSectionStart(section);
            return (x, Thickness + offset, SectionWidth!.Value, Thickness);
        }

        /// <summary>Проверяет размер с включёнными границами.</summary>
        /// <param name="errors">Обнаруженные ошибки.</param>
        /// <param name="propertyName">Имя проверяемого свойства.</param>
        /// <param name="value">Введённый размер.</param>
        /// <param name="lower">Допустимый минимум.</param>
        /// <param name="upper">Допустимый максимум.</param>
        /// <param name="symbol">Обозначение в тексте сообщения.</param>
        private static void CheckRange(
            Dictionary<string, string> errors,
            string propertyName,
            decimal value,
            decimal lower,
            decimal upper,
            char symbol)
        {
            if (value < lower || value > upper)
            {
                errors[propertyName] =
                    $"{symbol}: введите число от {lower} до {upper} мм.";
            }
        }

        /// <summary>Учитывает две стенки и N − 1 перегородок.</summary>
        /// <param name="count">Количество секций в ряду.</param>
        /// <returns>Длина, занятая стенками и перегородками, мм.</returns>
        private decimal GetWallsLength(int count) => (count + 1) * Thickness;

        /// <summary>Ограничивает длину корпуса по ширине секции.</summary>
        /// <param name="count">Число секций при расчёте.</param>
        /// <returns>Включительные границы длины в миллиметрах.</returns>
        private (decimal Min, decimal Max) GetLengthRange(int count)
        {
            decimal walls = GetWallsLength(count);
            decimal min = (MinSectionWidth * count) + walls;
            decimal max = (MaxSectionWidth * count) + walls;
            return (Math.Max(LowerLength, min), Math.Min(UpperLength, max));
        }

        /// <summary>Проверяет номер секции и оба зазора по оси Y.</summary>
        /// <param name="errors">Обнаруженные ошибки.</param>
        private void ValidateDivider(Dictionary<string, string> errors)
        {
            if (HasValidSectionCount
                && (DividedSection is not int index
                    || index < 1 || index > SectionCount))
            {
                errors[nameof(DividedSection)] =
                    $"Номер секции — от 1 до {SectionCount}.";
            }

            if (DividerOffset is not decimal offset || offset <= 0)
            {
                errors[nameof(DividerOffset)] =
                    "Отступ должен быть больше нуля.";
            }
            else if (DividerOffsetLimit is decimal limit)
            {
                if (offset >= limit)
                {
                    errors[nameof(DividerOffset)] =
                        "Уменьшите отступ D. За перегородкой нужен зазор.";
                    return;
                }

                // API 5 принимает double. Проверяем, что при преобразовании
                // обе грани перегородки останутся внутри секции.
                double front = (double)(Thickness + offset);
                double back = front + (double)Thickness;
                if (front <= (double)Thickness
                    || back >= (double)(Width - Thickness))
                {
                    errors[nameof(DividerOffset)] =
                        "Измените отступ D. Зазор слишком мал для САПР.";
                }
            }
        }
    }
}
