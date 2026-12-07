namespace Core.Tests
{
    using Xunit;

    /// <summary>Примеры из проекта системы, границы ТЗ и невозможные сочетания размеров.</summary>
    public sealed class OrganizerParametersTests
    {
        /// <summary>
        /// Проверяет размеры и расчётные границы для исходного примера в числовой модели.
        /// </summary>
        [Fact]
        public void DefaultsMatchTheApprovedMockup()
        {
            var parameters = new OrganizerParameters();
            Assert.Equal(300.0, parameters.Length);
            Assert.Equal(160.0, parameters.Width);
            Assert.Equal(100.0, parameters.Height);
            Assert.Equal(5.0, parameters.Thickness);
            Assert.Equal(4, parameters.SectionCount);
            Assert.Equal(68.75, parameters.SectionWidth);
            Assert.Equal(300.0, parameters.MinLength);
            Assert.Equal(331.25, parameters.MaxLength);
            Assert.Equal(175.0 / 3, parameters.MinSectionWidth, 10);
            Assert.Equal(68.75, parameters.MaxSectionWidth);
            Assert.Empty(parameters.Validate());
        }

        /// <summary>
        /// Проверяет нижнюю и верхнюю границы длины, допустимой при заданной ширине секций.
        /// </summary>
        /// <param name="length">Наружная длина, мм.</param>
        /// <param name="sectionWidth">Внутренняя ширина первых секций, мм.</param>
        /// <param name="valid">Ожидаемая допустимость набора.</param>
        [Theory]
        [InlineData(300, 70, false)]
        [InlineData(305, 70, true)]
        [InlineData(335, 70, true)]
        [InlineData(335.000001, 70, false)]
        [InlineData(304.999999, 70, false)]
        public void SectionWidthsRespectBothGeometricLimits(
            double length,
            double sectionWidth,
            bool valid)
        {
            var parameters = new OrganizerParameters
            {
                Length = length,
                SectionWidth = sectionWidth,
            };
            var errors = parameters.Validate();
            Assert.Equal(305.0, parameters.MinLength);
            Assert.Equal(335.0, parameters.MaxLength);
            if (valid)
            {
                Assert.Empty(errors);
            }
            else
            {
                Assert.Equal(2, errors.Count);
                Assert.Equal(errors["L"], errors["S"]);
                if (length == 300)
                {
                    Assert.Contains("65 мм", errors["S"]);
                }
            }
        }

        /// <summary>
        /// Проверяет ошибку N и неопределённые границы диапазонов при недопустимом числе секций.
        /// </summary>
        /// <param name="count">Количество секций.</param>
        [Theory]
        [InlineData(1)]
        [InlineData(0)]
        [InlineData(7)]
        public void InvalidCountPreventsDependentRanges(int count)
        {
            var parameters = new OrganizerParameters { SectionCount = count };
            Assert.True(double.IsNaN(parameters.MinLength));
            Assert.True(double.IsNaN(parameters.MaxLength));
            Assert.True(double.IsNaN(parameters.MinSectionWidth));
            Assert.True(double.IsNaN(parameters.MaxSectionWidth));
            Assert.True(parameters.Validate().ContainsKey("N"));
            Assert.Single(parameters.Validate());
        }

        /// <summary>
        /// Проверяет одновременную выдачу ошибок по всем шести неверным параметрам.
        /// </summary>
        /// <param name="length">Наружная длина, мм.</param>
        /// <param name="width">Наружная ширина, мм.</param>
        /// <param name="height">Наружная высота, мм.</param>
        /// <param name="thickness">Толщина элементов, мм.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="sectionWidth">Внутренняя ширина первых секций, мм.</param>
        [Theory]
        [InlineData(199.9, 99.9, 49.9, 2.9, 1, 29.9)]
        [InlineData(500.1, 250.1, 150.1, 10.1, 7, 100.1)]
        [InlineData(
            double.NaN,
            double.PositiveInfinity,
            double.NegativeInfinity,
            double.NaN,
            0,
            double.NaN)]
        public void AllInvalidParametersAreReported(
            double length,
            double width,
            double height,
            double thickness,
            int count,
            double sectionWidth)
        {
            var parameters = new OrganizerParameters
            {
                Length = length,
                Width = width,
                Height = height,
                Thickness = thickness,
                SectionCount = count,
                SectionWidth = sectionWidth,
            };
            var errors = parameters.Validate();
            Assert.Equal(6, errors.Count);
            foreach (string key in new[] { "L", "W", "H", "T", "N", "S" })
            {
                Assert.True(errors.ContainsKey(key));
            }
        }

        /// <summary>Проверяет результат валидации для граничных и дробных размеров.</summary>
        /// <param name="length">Наружная длина, мм.</param>
        /// <param name="width">Наружная ширина, мм.</param>
        /// <param name="height">Наружная высота, мм.</param>
        /// <param name="thickness">Толщина элементов, мм.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="sectionWidth">Внутренняя ширина первых секций, мм.</param>
        /// <param name="valid">Ожидаемый результат проверки.</param>
        [Theory]
        [InlineData(200, 100, 50, 3, 4, 30, true)]
        [InlineData(500, 250, 150, 10, 4, 100, false)]
        [InlineData(500, 250, 150, 10, 6, 70, true)]
        [InlineData(215, 160, 100, 5, 2, 100, true)]
        [InlineData(295.4, 160, 100, 5.2, 4, 67.35, true)]
        public void BoundaryValuesFollowGeometry(
            double length,
            double width,
            double height,
            double thickness,
            int count,
            double sectionWidth,
            bool valid)
        {
            var parameters = new OrganizerParameters
            {
                Length = length,
                Width = width,
                Height = height,
                Thickness = thickness,
                SectionCount = count,
                SectionWidth = sectionWidth,
            };
            Assert.Equal(valid, parameters.Validate().Count == 0);
        }

        /// <summary>
        /// Проверяет пояснения для случаев, когда диапазон S или диапазон L оказывается пустым.
        /// </summary>
        [Fact]
        public void ImpossibleIntervalsAreExplained()
        {
            var parameters = new OrganizerParameters
            {
                Length = 200,
                SectionCount = 6,
                Thickness = 10,
                SectionWidth = 30,
            };
            Assert.Equal(30.0, parameters.MinSectionWidth);
            Assert.True(parameters.MinSectionWidth > parameters.MaxSectionWidth);
            Assert.Contains("допустимых значений S нет", parameters.Validate()["S"]);

            parameters.SectionWidth = 95;
            Assert.Equal(500.0, parameters.MaxLength);
            Assert.True(parameters.MinLength > parameters.MaxLength);
            Assert.Contains("допустимых значений L нет", parameters.Validate()["L"]);
        }

        /// <summary>
        /// Проверяет, что ошибка исходного размера не порождает дополнительную ошибку
        /// совместимости.
        /// </summary>
        /// <param name="thickness">Толщина элементов, мм.</param>
        /// <param name="sectionWidth">Внутренняя ширина первых секций, мм.</param>
        /// <param name="symbol">Обозначение поля, для которого ожидается ошибка.</param>
        [Theory]
        [InlineData(2, 68.75, "T")]
        [InlineData(5, 101, "S")]
        public void InvalidGeometricInputIsReportedByItself(
            double thickness,
            double sectionWidth,
            string symbol)
        {
            var parameters = new OrganizerParameters
            {
                Thickness = thickness,
                SectionWidth = sectionWidth,
            };
            var errors = parameters.Validate();
            Assert.Single(errors);
            Assert.True(errors.ContainsKey(symbol));
        }

        /// <summary>
        /// Проверяет ограничение расчётных границ абсолютными пределами длины и ширины секции.
        /// </summary>
        [Fact]
        public void GeometricRangesRespectTheFixedLimits()
        {
            var parameters = new OrganizerParameters
            {
                Length = 500,
                SectionCount = 2,
                SectionWidth = 30,
            };
            Assert.Equal(200.0, parameters.MinLength);
            Assert.Equal(100.0, parameters.MaxSectionWidth);
        }

        /// <summary>
        /// Проверяет, что ошибка наружной ширины и несовместимость L и S видны одновременно.
        /// </summary>
        [Fact]
        public void IndependentErrorsDoNotHideGeometryErrors()
        {
            var parameters = new OrganizerParameters { Width = 90, SectionWidth = 70 };
            var errors = parameters.Validate();
            Assert.Equal(3, errors.Count);
            Assert.True(errors.ContainsKey("W"));
            Assert.Equal(errors["L"], errors["S"]);
            parameters.Width = 160;
            parameters.Length = 305;
            Assert.Empty(parameters.Validate());
        }

        /// <summary>
        /// Проверяет сохранение введённых размеров и независимость результатов двух вызовов
        /// Validate().
        /// </summary>
        [Fact]
        public void ValidationKeepsUserValuesAndReturnsFreshErrors()
        {
            var parameters = new OrganizerParameters { SectionWidth = 70 };
            var oldErrors = parameters.Validate();
            Assert.Equal(70.0, parameters.SectionWidth);
            Assert.Equal(300.0, parameters.Length);
            parameters.SectionWidth = 68.75;
            Assert.Empty(parameters.Validate());
            Assert.Equal(2, oldErrors.Count);
        }
    }
}
