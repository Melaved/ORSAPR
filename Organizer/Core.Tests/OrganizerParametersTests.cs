namespace Core.Tests
{
    using System;

    using Xunit;

    /// <summary>
    /// Проверки геометрии и границ параметров в миллиметрах.
    /// </summary>
    public sealed class OrganizerParametersTests
    {
        /// <summary>Пустая модель требует ввода размеров.</summary>
        [Fact]
        public void NewParametersHaveNoReadyMadeDimensions()
        {
            var empty = new OrganizerParameters();
            Assert.Equal(0, empty.Length);
            Assert.Null(empty.SectionWidth);
            Assert.Null(empty.LengthRange);
            Assert.Equal(200m, empty.MinLength);
            Assert.Equal(500m, empty.MaxLength);
            Assert.Equal((2, 6), empty.SectionCountRange);
            Assert.Equal(5, empty.Validate().Count);
        }

        /// <summary>Все секции занимают внутреннюю длину корпуса.</summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="exactWidth">
        /// Ожидаемая ширина для случая с целым результатом.
        /// </param>
        [Theory]
        [InlineData(441, 70)]
        [InlineData(470, 0)]
        public void AllCompartmentsFillTheCase(int length, int exactWidth)
        {
            var model = Create(length: length, count: 6, thickness: 3);
            Assert.Empty(model.Validate());
            decimal width = model.SectionWidth!.Value;
            if (exactWidth > 0)
            {
                Assert.Equal(exactWidth, width);
            }

            Assert.Equal((201m, 500m), model.LengthRange!.Value);
            Assert.Equal(201m, model.MinLength);
            Assert.Equal(500m, model.MaxLength);
            Assert.Equal(3m, model.GetSectionStart(1));
            for (int section = 2; section <= 6; section++)
            {
                decimal previous = model.GetSectionStart(section - 1);
                decimal pitch = model.GetSectionStart(section) - previous;
                Assert.Equal((double)width, (double)(pitch - 3), 10);
            }

            decimal end = model.GetSectionStart(6) + width + 3;
            Assert.Equal((double)length, (double)end, 10);
        }

        /// <summary>Проверяет границы длины и расчётной ширины.</summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="thickness">Толщина элементов.</param>
        /// <param name="valid">Ожидаемая допустимость.</param>
        [Theory]
        [InlineData(200, 6, 3, false)]
        [InlineData(201, 6, 3, true)]
        [InlineData(215, 2, 5, true)]
        [InlineData(216, 2, 5, false)]
        [InlineData(199, 4, 5, false)]
        [InlineData(500, 6, 5, true)]
        [InlineData(501, 6, 5, false)]
        public void WidthAndLengthLimitsAreInclusive(
            int length,
            int count,
            int thickness,
            bool valid)
        {
            var model = Create(
                length: length,
                count: count,
                thickness: thickness);
            Assert.Equal(valid, model.Validate().Count == 0);
        }

        /// <summary>
        /// Сверяет оба направления зависимости L и N с исходным
        /// неравенством для ширины секций на всех целых размерах L и T.
        /// </summary>
        [Fact]
        public void LengthAndCountRangesAgreeWithSectionWidth()
        {
            for (int length = 200; length <= 500; length++)
            {
                for (int thickness = 3; thickness <= 10; thickness++)
                {
                    for (int count = 2; count <= 6; count++)
                    {
                        var model = Create(
                            length: length,
                            count: count,
                            thickness: thickness);
                        int space = length - ((count + 1) * thickness);
                        bool fits = space >= 30 * count
                            && space <= 100 * count;
                        var lengths = model.LengthRange!.Value;
                        var counts = model.SectionCountRange;

                        Assert.Equal(
                            fits,
                            length >= lengths.Min && length <= lengths.Max);
                        Assert.Equal(
                            fits,
                            count >= counts.Min && count <= counts.Max);
                        Assert.Equal(fits, model.Validate().Count == 0);
                    }
                }
            }
        }

        /// <summary>Проверяет смену диапазона N около границы.</summary>
        [Fact]
        public void SectionCountLimitsUseExactDimensions()
        {
            Assert.Equal((2, 6), Create(thickness: 0).SectionCountRange);
            Assert.Equal((2, 5), Create(214.9999m).SectionCountRange);
            Assert.Equal((2, 6), Create(215).SectionCountRange);
            Assert.Equal((3, 6), Create(215.0001m).SectionCountRange);
            Assert.Equal((5, 6), Create(length: 470).SectionCountRange);
            var thickWalls = Create(200, thickness: 10);
            Assert.Equal((2, 4), thickWalls.SectionCountRange);
        }

        /// <summary>
        /// Геометрия проверяется до усечения числа для экрана.
        /// </summary>
        [Fact]
        public void WidthValidationUsesUntruncatedValue()
        {
            var model = Create(length: 215.0001m, count: 2);
            Assert.True(model.SectionWidth > 100m);
            Assert.Contains(nameof(model.Length), model.Validate().Keys);
        }

        /// <summary>Ошибка привязана к соответствующему полю.</summary>
        /// <param name="width">Наружная ширина.</param>
        /// <param name="height">Наружная высота.</param>
        /// <param name="thickness">Толщина элементов.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="key">Имя свойства с ошибкой.</param>
        [Theory]
        [InlineData(99, 50, 3, 4, nameof(OrganizerParameters.Width))]
        [InlineData(251, 50, 3, 4, nameof(OrganizerParameters.Width))]
        [InlineData(100, 49, 3, 4, nameof(OrganizerParameters.Height))]
        [InlineData(250, 151, 3, 4, nameof(OrganizerParameters.Height))]
        [InlineData(100, 50, 2, 4, nameof(OrganizerParameters.Thickness))]
        [InlineData(100, 50, 11, 4, nameof(OrganizerParameters.Thickness))]
        [InlineData(100, 50, 3, 1, nameof(OrganizerParameters.SectionCount))]
        [InlineData(100, 50, 3, 7, nameof(OrganizerParameters.SectionCount))]
        public void LimitsIdentifyTheInvalidInput(
            int width,
            int height,
            int thickness,
            int count,
            string key)
        {
            var model = Create(
                width: width,
                height: height,
                thickness: thickness,
                count: count);
            Assert.Contains(key, model.Validate().Keys);
        }

        /// <summary>
        /// Перегородка допустима только внутри выбранной секции.
        /// </summary>
        /// <param name="section">Номер секции.</param>
        /// <param name="distance">Отступ от стенки.</param>
        /// <param name="valid">Ожидаемая допустимость.</param>
        [Theory]
        [InlineData(1, 1, true)]
        [InlineData(4, 144, true)]
        [InlineData(0, 10, false)]
        [InlineData(5, 10, false)]
        [InlineData(1, 0, false)]
        [InlineData(1, -1, false)]
        [InlineData(1, 145, false)]
        [InlineData(1, 146, false)]
        [InlineData(null, 10, false)]
        [InlineData(1, null, false)]
        [InlineData(null, null, true)]
        public void DividerMustFitInsideChosenSection(
            int? section,
            int? distance,
            bool valid)
        {
            var model = Create(section: section, offset: distance);
            Assert.Equal(valid, model.Validate().Count == 0);
        }

        /// <summary>
        /// Независимые ошибки не мешают проверке остальных размеров.
        /// </summary>
        [Fact]
        public void DividerValidationHandlesInvalidDimensions()
        {
            Assert.Contains(
                nameof(OrganizerParameters.Width),
                Create(width: 0, section: 1, offset: 1).Validate().Keys);
            Assert.Contains(
                nameof(OrganizerParameters.Thickness),
                Create(thickness: 0, section: 1, offset: 1).Validate().Keys);
            Assert.Empty(Create(section: 2, offset: 144.99999m).Validate());
            var maximum = Create(width: 250, height: 150, thickness: 10);
            Assert.Empty(maximum.Validate());
        }

        /// <summary>
        /// Индекс секции проверяется до расчёта координаты.
        /// </summary>
        /// <param name="index">Проверяемый номер.</param>
        /// <param name="count">Количество секций.</param>
        [Theory]
        [InlineData(0, 4)]
        [InlineData(5, 4)]
        [InlineData(1, 1)]
        public void InvalidSectionHasNoStartCoordinate(int index, int count)
        {
            var model = Create(count: count);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                model.GetSectionStart(index));
        }

        /// <summary>
        /// Проверяет координаты, толщину и оба зазора в выбранной секции.
        /// </summary>
        /// <param name="section">Номер секции от левой стенки.</param>
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(6)]
        public void DividerSpansExactlyOneSection(int section)
        {
            var model = Create(
                length: 470,
                width: 150,
                thickness: 3,
                count: 6,
                section: section,
                offset: 70);

            Assert.Empty(model.Validate());
            Assert.Equal(141m, model.DividerOffsetLimit);
            var divider = model.GetDividerBounds();
            Assert.NotNull(divider);
            var bounds = divider.Value;
            decimal expectedX = 3m + ((section - 1) * (467m / 6));
            Assert.Equal(expectedX, bounds.X, 20);
            Assert.Equal(449m / 6, bounds.Length);
            Assert.Equal(3m, bounds.Width);
            Assert.Equal(70m, bounds.Y - 3);
            Assert.Equal(71m, 150 - 3 - bounds.Y - bounds.Width);
        }

        /// <summary>Номер проверяется только при допустимом N.</summary>
        [Fact]
        public void InvalidCountDoesNotSuggestImpossibleSectionIndex()
        {
            var model = Create(count: 0, section: 1, offset: 70);
            var errors = model.Validate();

            Assert.Contains(nameof(model.SectionCount), errors.Keys);
            Assert.DoesNotContain(nameof(model.DividedSection), errors.Keys);
        }

        /// <summary>Неполные данные не задают контур.</summary>
        [Fact]
        public void MissingDividerInputsHaveNoBounds()
        {
            Assert.Null(Create().GetDividerBounds());
            Assert.Null(Create(section: 1).GetDividerBounds());
            Assert.Null(Create(offset: 10).GetDividerBounds());
        }

        /// <summary>Учитываются обе стенки и толщина перегородки.</summary>
        [Fact]
        public void FractionalOffsetMustLeaveSpaceOnBothSides()
        {
            var exact = Create(
                width: 105.2m,
                thickness: 5.1m,
                section: 2,
                offset: 89.9m);
            var inside = Create(
                width: 105.2m,
                thickness: 5.1m,
                section: 2,
                offset: 89.8999m);

            Assert.Equal(89.9m, exact.DividerOffsetLimit);
            Assert.Contains(
                nameof(exact.DividerOffset),
                exact.Validate().Keys);
            Assert.Empty(inside.Validate());
        }

        /// <summary>
        /// Оба зазора должны сохраниться при передаче координат в САПР.
        /// </summary>
        [Fact]
        public void DividerCannotTouchWallAfterCoordinateConversion()
        {
            const decimal gap = 0.00000000000000000001m;
            var front = Create(section: 1, offset: gap);
            var back = Create(section: 4, offset: 145m - gap);

            const string key = nameof(OrganizerParameters.DividerOffset);
            Assert.Contains("Зазор", front.Validate()[key]);
            Assert.Contains("Зазор", back.Validate()[key]);
        }

        /// <summary>Создаёт исходные данные конкретного теста.</summary>
        /// <param name="length">Длина корпуса.</param>
        /// <param name="width">Ширина корпуса.</param>
        /// <param name="height">Высота корпуса.</param>
        /// <param name="thickness">Толщина элементов.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="section">Номер разделяемой секции.</param>
        /// <param name="offset">Отступ перегородки от стенки.</param>
        /// <returns>Параметры для проверки.</returns>
        private static OrganizerParameters Create(
            decimal length = 300,
            decimal width = 160,
            decimal height = 100,
            decimal thickness = 5,
            int count = 4,
            int? section = null,
            decimal? offset = null)
        {
            return new OrganizerParameters
            {
                Length = length,
                Width = width,
                Height = height,
                Thickness = thickness,
                SectionCount = count,
                DividedSection = section,
                DividerOffset = offset,
            };
        }
    }
}
