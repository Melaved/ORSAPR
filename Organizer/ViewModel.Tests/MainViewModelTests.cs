namespace ViewModel.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using Xunit;

    /// <summary>Проверки ввода параметров, ошибок формы и доступности построения.</summary>
    public sealed class MainViewModelTests
    {
        /// <summary>
        /// Проверяет, что форма открывается с пустыми полями и ожидает ввода размеров.
        /// </summary>
        [Fact]
        public void NewWindowHasSixEmptyInputsAndWaitsForUser()
        {
            var form = new MainViewModel();
            AssertEmptyForm(form);
            Assert.Contains("200–500 мм", form.LengthRangeText);
            Assert.Contains("30–100 мм", form.SectionWidthRangeText);
        }

        /// <summary>
        /// Проверяет доступность построения при заполнении, очистке и повторном вводе высоты.
        /// </summary>
        [Fact]
        public void LastRequiredInputEnablesBuildAndClearingItDisablesBuild()
        {
            var form = new MainViewModel
            {
                LengthText = "300",
                WidthText = "160",
                ThicknessText = "5",
                SectionCountText = "4",
                SectionWidthText = "68,75",
            };

            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
            Assert.Contains("331,25", form.LengthRangeText);
            form.HeightText = "100";
            Assert.True(form.BuildCommand.CanExecute(null));
            form.HeightText = "";
            Assert.False(form.BuildCommand.CanExecute(null));
            Assert.NotEmpty(form[nameof(form.HeightText)]);
            form.HeightText = "100";
            Assert.True(form.BuildCommand.CanExecute(null));
        }

        /// <summary>
        /// Проверяет, что при первой ошибке подсвечивается только отредактированное поле.
        /// </summary>
        [Fact]
        public void FirstInvalidInputDoesNotHighlightUntouchedFields()
        {
            var form = new MainViewModel { WidthText = "99" };
            Assert.NotEmpty(form[nameof(form.WidthText)]);
            Assert.Empty(form[nameof(form.LengthText)]);
            Assert.Empty(form[nameof(form.SectionCountText)]);
            Assert.True(form.HasErrors);
            form.WidthText = "160";
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Проверяет ввод дробной ширины секции с точкой или запятой.</summary>
        /// <param name="text">Строка ширины секции с выбранным десятичным разделителем.</param>
        [Theory]
        [InlineData("68,75")]
        [InlineData("68.75")]
        public void BothDecimalSeparatorsAreAccepted(string text)
        {
            var form = CreateFilledForm();
            form.SectionWidthText = text;
            Assert.True(form.BuildCommand.CanExecute(null));
            Assert.False(form.HasErrors);
            Assert.Equal(text, form.SectionWidthText);
        }

        /// <summary>
        /// Проверяет подсветку L и S с одним общим пояснением и её снятие после исправления.
        /// </summary>
        [Fact]
        public void GeometryHighlightsBothFieldsWithOneExplanation()
        {
            var form = CreateFilledForm();
            var changed = new HashSet<string?>();
            form.ErrorsChanged += (_, args) => changed.Add(args.PropertyName);
            form.SectionWidthText = "70";
            string lengthError = Assert.Single(
                form.GetErrors(nameof(form.LengthText)).Cast<string>());
            string sectionError = Assert.Single(
                form.GetErrors(nameof(form.SectionWidthText)).Cast<string>());
            Assert.Equal(lengthError, sectionError);
            Assert.Contains(nameof(form.LengthText), changed);
            Assert.Contains(nameof(form.SectionWidthText), changed);
            Assert.Empty(form[nameof(form.LengthText)]);
            Assert.Contains("65 мм", form[nameof(form.SectionWidthText)]);
            Assert.False(form.BuildCommand.CanExecute(null));
            changed.Clear();
            form.LengthText = "305";
            Assert.False(form.HasErrors);
            Assert.Contains(nameof(form.LengthText), changed);
            Assert.Contains(nameof(form.SectionWidthText), changed);
            Assert.Empty(form[nameof(form.SectionWidthText)]);
            Assert.True(form.BuildCommand.CanExecute(null));
        }

        /// <summary>
        /// Проверяет блокировку построения и зависимых диапазонов при неверном N.
        /// </summary>
        /// <param name="count">Текст, введённый в поле количества секций.</param>
        [Theory]
        [InlineData("")]
        [InlineData("четыре")]
        [InlineData("4,5")]
        [InlineData("0")]
        [InlineData("7")]
        public void InvalidCountPreventsBuildAndSuppressesDependentRanges(string count)
        {
            var form = CreateFilledForm();
            form.SectionCountText = count;
            Assert.True(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
            Assert.Equal(count, form.SectionCountText);
            Assert.Contains("пока не рассчитан", form.LengthRangeText);
            Assert.Contains("пока не рассчитан", form.SectionWidthRangeText);
        }

        /// <summary>
        /// Проверяет очистку ошибочных полей и возможность продолжать ввод после сброса.
        /// </summary>
        [Fact]
        public void ResetRecoversAfterMultipleInvalidEdits()
        {
            var form = CreateFilledForm();
            form.LengthText = "abc";
            form.WidthText = "";
            form.SectionCountText = "3,5";
            Assert.NotEmpty(form[nameof(form.LengthText)]);
            Assert.NotEmpty(form[nameof(form.WidthText)]);
            Assert.NotEmpty(form[nameof(form.SectionCountText)]);
            var cleared = new HashSet<string?>();
            form.ErrorsChanged += (_, args) => cleared.Add(args.PropertyName);
            form.ResetCommand.Execute(null);
            AssertEmptyForm(form);
            Assert.Contains(nameof(form.LengthText), cleared);
            Assert.Contains(nameof(form.WidthText), cleared);
            Assert.Contains(nameof(form.SectionCountText), cleared);
            form.LengthText = "305";
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Проверяет подсказки для двух секций предельной ширины при дробной T.</summary>
        [Fact]
        public void SingleAllowedLengthIsShownForTwoFullWidthSections()
        {
            var form = CreateFilledForm();
            form.SectionCountText = "2";
            form.ThicknessText = "3,07";
            form.SectionWidthText = "100";
            form.LengthText = "209,21";

            Assert.False(form.HasErrors);
            Assert.True(form.BuildCommand.CanExecute(null));
            Assert.Equal("Допустимо: 209,21 мм", form.LengthRangeText);
            Assert.Equal("Допустимо: 100 мм", form.SectionWidthRangeText);
        }

        /// <summary>Проверяет подсказки для действительно пустых диапазонов S и L.</summary>
        [Fact]
        public void ImpossibleRangesStillDisableBuildAndExplainTheEmptyInterval()
        {
            var form = CreateFilledForm();
            form.LengthText = "200";
            form.SectionCountText = "6";
            form.ThicknessText = "10";
            form.SectionWidthText = "30";

            Assert.Contains("допустимых значений нет", form.SectionWidthRangeText);
            Assert.False(form.BuildCommand.CanExecute(null));

            form.SectionWidthText = "95";
            Assert.Contains("допустимых значений нет", form.LengthRangeText);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Заполняет форму значениями контрольного примера.</summary>
        /// <returns>Форма с допустимыми размерами и четырьмя секциями.</returns>
        private static MainViewModel CreateFilledForm()
        {
            return new MainViewModel
            {
                LengthText = "300",
                WidthText = "160",
                HeightText = "100",
                ThicknessText = "5",
                SectionCountText = "4",
                SectionWidthText = "68,75",
            };
        }

        /// <summary>
        /// Проверяет начальное состояние полей, ошибок, команды построения и подсказки.
        /// </summary>
        /// <param name="form">Проверяемая модель представления.</param>
        private static void AssertEmptyForm(MainViewModel form)
        {
            Assert.Empty(form.LengthText);
            Assert.Empty(form.WidthText);
            Assert.Empty(form.HeightText);
            Assert.Empty(form.ThicknessText);
            Assert.Empty(form.SectionCountText);
            Assert.Empty(form.SectionWidthText);
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
            Assert.Contains("Введите", form.StatusMessage);
        }
    }
}
