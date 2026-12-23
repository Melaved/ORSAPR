namespace Core.Tests
{
    using System;

    using NUnit.Framework;

    /// <summary>
    /// Проверки геометрии и границ параметров в миллиметрах.
    /// </summary>
    [TestFixture]
    public sealed class OrganizerParametersTests
    {
        /// <summary>Пустая модель требует ввода размеров.</summary>
        [Test]
        public void NewParametersHaveNoReadyMadeDimensions()
        {
            var empty = new OrganizerParameters();
            Assert.That(empty.Length, Is.EqualTo(0m));
            Assert.That(empty.SectionWidth, Is.Null);
            Assert.That(empty.LengthRange, Is.Null);
            Assert.That(empty.MinLength, Is.EqualTo(200m));
            Assert.That(empty.MaxLength, Is.EqualTo(500m));
            Assert.That(empty.SectionCountRange, Is.EqualTo((2, 6)));
            Assert.That(empty.Validate(), Has.Count.EqualTo(5));
        }

        /// <summary>Все секции занимают внутреннюю длину корпуса.</summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="exactWidth">
        /// Ожидаемая ширина для случая с целым результатом.
        /// </param>
        [TestCase(441, 70)]
        [TestCase(470, 0)]
        public void AllCompartmentsFillTheCase(int length, int exactWidth)
        {
            var model = Create(length: length, count: 6, thickness: 3);
            Assert.That(model.Validate(), Is.Empty);
            decimal width = model.SectionWidth!.Value;
            if (exactWidth > 0)
            {
                Assert.That(width, Is.EqualTo((decimal)exactWidth));
            }

            Assert.That(model.LengthRange!.Value, Is.EqualTo((201m, 500m)));
            Assert.That(model.MinLength, Is.EqualTo(201m));
            Assert.That(model.MaxLength, Is.EqualTo(500m));
            Assert.That(model.GetSectionStart(1), Is.EqualTo(3m));
            for (int section = 2; section <= 6; section++)
            {
                decimal previous = model.GetSectionStart(section - 1);
                decimal pitch = model.GetSectionStart(section) - previous;
                Assert.That(pitch - 3, Is.EqualTo(width).Within(1e-10m));
            }

            decimal end = model.GetSectionStart(6) + width + 3;
            Assert.That(end, Is.EqualTo((decimal)length).Within(1e-10m));
        }

        /// <summary>Проверяет границы длины и расчётной ширины.</summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="thickness">Толщина элементов.</param>
        /// <param name="valid">Ожидаемая допустимость.</param>
        [TestCase(200, 6, 3, false)]
        [TestCase(201, 6, 3, true)]
        [TestCase(215, 2, 5, true)]
        [TestCase(216, 2, 5, false)]
        [TestCase(199, 4, 5, false)]
        [TestCase(500, 6, 5, true)]
        [TestCase(501, 6, 5, false)]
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
            Assert.That(model.Validate().Count == 0, Is.EqualTo(valid));
        }

        /// <summary>
        /// Сверяет оба направления зависимости L и N с исходным
        /// неравенством для ширины секций на всех целых размерах L и T.
        /// </summary>
        [Test]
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

                        Assert.That(
                            length >= lengths.Min && length <= lengths.Max,
                            Is.EqualTo(fits));
                        Assert.That(
                            count >= counts.Min && count <= counts.Max,
                            Is.EqualTo(fits));
                        Assert.That(
                            model.Validate().Count == 0,
                            Is.EqualTo(fits));
                    }
                }
            }
        }

        /// <summary>Проверяет смену диапазона N около границы.</summary>
        [Test]
        public void SectionCountLimitsUseExactDimensions()
        {
            Assert.That(
                Create(thickness: 0).SectionCountRange,
                Is.EqualTo((2, 6)));
            Assert.That(
                Create(214.9999m).SectionCountRange,
                Is.EqualTo((2, 5)));
            Assert.That(Create(215).SectionCountRange, Is.EqualTo((2, 6)));
            Assert.That(
                Create(215.0001m).SectionCountRange,
                Is.EqualTo((3, 6)));
            Assert.That(
                Create(length: 470).SectionCountRange,
                Is.EqualTo((5, 6)));
            var thickWalls = Create(200, thickness: 10);
            Assert.That(thickWalls.SectionCountRange, Is.EqualTo((2, 4)));
        }

        /// <summary>
        /// Геометрия проверяется до усечения числа для экрана.
        /// </summary>
        [Test]
        public void WidthValidationUsesUntruncatedValue()
        {
            var model = Create(length: 215.0001m, count: 2);
            Assert.That(model.SectionWidth, Is.GreaterThan(100m));
            Assert.That(
                model.Validate(),
                Does.ContainKey(nameof(model.Length)));
        }

        /// <summary>Ошибка привязана к соответствующему полю.</summary>
        /// <param name="width">Наружная ширина.</param>
        /// <param name="height">Наружная высота.</param>
        /// <param name="thickness">Толщина элементов.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="key">Имя свойства с ошибкой.</param>
        [TestCase(99, 50, 3, 4, nameof(OrganizerParameters.Width))]
        [TestCase(251, 50, 3, 4, nameof(OrganizerParameters.Width))]
        [TestCase(100, 49, 3, 4, nameof(OrganizerParameters.Height))]
        [TestCase(250, 151, 3, 4, nameof(OrganizerParameters.Height))]
        [TestCase(100, 50, 2, 4, nameof(OrganizerParameters.Thickness))]
        [TestCase(100, 50, 11, 4, nameof(OrganizerParameters.Thickness))]
        [TestCase(100, 50, 3, 1, nameof(OrganizerParameters.SectionCount))]
        [TestCase(100, 50, 3, 7, nameof(OrganizerParameters.SectionCount))]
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
            Assert.That(model.Validate(), Does.ContainKey(key));
        }

        /// <summary>
        /// Перегородка допустима только внутри выбранной секции.
        /// </summary>
        /// <param name="section">Номер секции.</param>
        /// <param name="distance">Отступ от стенки.</param>
        /// <param name="valid">Ожидаемая допустимость.</param>
        [TestCase(1, 1, true)]
        [TestCase(4, 144, true)]
        [TestCase(0, 10, false)]
        [TestCase(5, 10, false)]
        [TestCase(1, 0, false)]
        [TestCase(1, -1, false)]
        [TestCase(1, 145, false)]
        [TestCase(1, 146, false)]
        [TestCase(null, 10, false)]
        [TestCase(1, null, false)]
        [TestCase(null, null, true)]
        public void DividerMustFitInsideChosenSection(
            int? section,
            int? distance,
            bool valid)
        {
            var model = Create(section: section, offset: distance);
            Assert.That(model.Validate().Count == 0, Is.EqualTo(valid));
        }

        /// <summary>
        /// Независимые ошибки не мешают проверке остальных размеров.
        /// </summary>
        [Test]
        public void DividerValidationHandlesInvalidDimensions()
        {
            Assert.That(
                Create(width: 0, section: 1, offset: 1).Validate(),
                Does.ContainKey(nameof(OrganizerParameters.Width)));
            Assert.That(
                Create(thickness: 0, section: 1, offset: 1).Validate(),
                Does.ContainKey(nameof(OrganizerParameters.Thickness)));
            Assert.That(
                Create(section: 2, offset: 144.99999m).Validate(),
                Is.Empty);
            var maximum = Create(width: 250, height: 150, thickness: 10);
            Assert.That(maximum.Validate(), Is.Empty);
        }

        /// <summary>
        /// Индекс секции проверяется до расчёта координаты.
        /// </summary>
        /// <param name="index">Проверяемый номер.</param>
        /// <param name="count">Количество секций.</param>
        [TestCase(0, 4)]
        [TestCase(5, 4)]
        [TestCase(1, 1)]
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
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        public void DividerSpansExactlyOneSection(int section)
        {
            var model = Create(
                length: 470,
                width: 150,
                thickness: 3,
                count: 6,
                section: section,
                offset: 70);

            Assert.That(model.Validate(), Is.Empty);
            Assert.That(model.DividerOffsetLimit, Is.EqualTo(141m));
            var divider = model.GetDividerBounds();
            Assert.That(divider, Is.Not.Null);
            var bounds = divider!.Value;
            decimal expectedX = 3m + ((section - 1) * (467m / 6));
            Assert.That(bounds.X, Is.EqualTo(expectedX).Within(1e-20m));
            Assert.That(bounds.Length, Is.EqualTo(449m / 6));
            Assert.That(bounds.Width, Is.EqualTo(3m));
            Assert.That(bounds.Y - 3, Is.EqualTo(70m));
            Assert.That(150 - 3 - bounds.Y - bounds.Width, Is.EqualTo(71m));
        }

        /// <summary>Номер проверяется только при допустимом N.</summary>
        [Test]
        public void InvalidCountDoesNotSuggestImpossibleSectionIndex()
        {
            var model = Create(count: 0, section: 1, offset: 70);
            var errors = model.Validate();

            Assert.That(errors, Does.ContainKey(nameof(model.SectionCount)));
            Assert.That(
                errors,
                Does.Not.ContainKey(nameof(model.DividedSection)));
        }

        /// <summary>Неполные данные не задают контур.</summary>
        [Test]
        public void MissingDividerInputsHaveNoBounds()
        {
            Assert.That(Create().GetDividerBounds(), Is.Null);
            Assert.That(Create(section: 1).GetDividerBounds(), Is.Null);
            Assert.That(Create(offset: 10).GetDividerBounds(), Is.Null);
        }

        /// <summary>Учитываются обе стенки и толщина перегородки.</summary>
        [Test]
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

            Assert.That(exact.DividerOffsetLimit, Is.EqualTo(89.9m));
            Assert.That(
                exact.Validate(),
                Does.ContainKey(nameof(exact.DividerOffset)));
            Assert.That(inside.Validate(), Is.Empty);
        }

        /// <summary>
        /// Оба зазора должны сохраниться при передаче координат в САПР.
        /// </summary>
        [Test]
        public void DividerCannotTouchWallAfterCoordinateConversion()
        {
            const decimal gap = 0.00000000000000000001m;
            var front = Create(section: 1, offset: gap);
            var back = Create(section: 4, offset: 145m - gap);

            const string key = nameof(OrganizerParameters.DividerOffset);
            Assert.That(front.Validate()[key], Does.Contain("Зазор"));
            Assert.That(back.Validate()[key], Does.Contain("Зазор"));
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
