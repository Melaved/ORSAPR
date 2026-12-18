namespace ViewModel.Tests
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using Xunit;

    /// <summary>
    /// Проверки ввода и команд с заменой построителя КОМПАС.
    /// </summary>
    public sealed class MainViewModelTests
    {
        /// <summary>Проверяет состояние только что открытой формы.</summary>
        [Fact]
        public void EmptyFormHasNoParametersOrErrors()
        {
            var form = new MainViewModel(new MockBuilder());
            Assert.Empty(form.LengthText);
            Assert.Empty(form.WidthText);
            Assert.Empty(form.HeightText);
            Assert.Empty(form.ThicknessText);
            Assert.Empty(form.SectionCountText);
            Assert.Empty(form.SectionWidthText);
            Assert.Equal("Допустимо: 200–500 мм", form.LengthRangeText);
            Assert.Equal("Допустимо: 100–250 мм", form.WidthRangeText);
            Assert.Equal("Допустимо: 50–150 мм", form.HeightRangeText);
            Assert.Equal("Допустимо: 3–10 мм", form.ThicknessRangeText);
            Assert.Equal("Допустимо: 30–100 мм", form.SectionWidthRangeText);
            Assert.Contains("от 2 до 6", form.SectionCountRangeText);
            Assert.False(form.HasDivider);
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>
        /// Контрольные наборы из руководства проходят через форму
        /// до построителя с исходными габаритами и без перегородки.
        /// </summary>
        /// <param name="length">Длина корпуса.</param>
        /// <param name="width">Ширина корпуса.</param>
        /// <param name="height">Высота корпуса.</param>
        /// <param name="thickness">Толщина элементов в мм.</param>
        /// <param name="count">Количество секций.</param>
        /// <param name="shown">Расчётная ширина на экране.</param>
        [Theory]
        [InlineData(200, 100, 50, 3.0, 2, "95,5")]
        [InlineData(350, 175, 100, 6.5, 4, "79,375")]
        [InlineData(500, 250, 150, 10.0, 6, "71,666")]
        public void BuildPassesOriginalDimensions(
            int length,
            int width,
            int height,
            double thickness,
            int count,
            string shown)
        {
            var builder = new MockBuilder();
            var form = new MainViewModel(builder)
            {
                LengthText = $"{length}",
                WidthText = $"{width}",
                HeightText = $"{height}",
                ThicknessText = $"{thickness}",
                SectionCountText = $"{count}",
            };

            Assert.Equal(shown, form.SectionWidthText);
            form.BuildCommand.Execute(null);

            var model = Assert.Single(builder.Calls);
            Assert.Equal(length, model.Length);
            Assert.Equal(width, model.Width);
            Assert.Equal(height, model.Height);
            Assert.Equal((decimal)thickness, model.Thickness);
            Assert.Equal(count, model.SectionCount);
            Assert.Null(model.GetDividerBounds());
        }

        /// <summary>
        /// Отображение усекается, а построитель получает полный размер.
        /// </summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="shown">Ожидаемый текст ширины.</param>
        [Theory]
        [InlineData("470,004", "74,834")]
        [InlineData("470.0039", "74,833")]
        [InlineData("470", "74,833")]
        public void DisplayTruncatesButBuildUsesFullWidth(
            string length,
            string shown)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.LengthText = length;
            Assert.Equal(shown, form.SectionWidthText);
            form.BuildCommand.Execute(null);
            var model = Assert.Single(builder.Calls);
            Assert.Equal((model.Length - 21) / 6, model.SectionWidth);
            Assert.Equal("Модель построена.", form.StatusMessage);
        }

        /// <summary>
        /// Ошибочное количество секций блокирует построение.
        /// </summary>
        /// <param name="text">Введённый текст.</param>
        [Theory]
        [InlineData("oops")]
        [InlineData("4.5")]
        [InlineData("7")]
        public void InvalidCountPreventsBuild(string text)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.SectionCountText = text;
            Assert.True(form.HasErrors);
            Assert.Empty(form.SectionWidthText);
            Assert.False(form.BuildCommand.CanExecute(null));
            form.BuildCommand.Execute(null);
            Assert.Empty(builder.Calls);
        }

        /// <summary>Усечение подсказки не ослабляет границу.</summary>
        [Fact]
        public void LengthHintTruncatesButValidationUsesExactLimit()
        {
            var form = FilledForm(new MockBuilder());
            form.ThicknessText = "3,12349";
            Assert.Equal("Допустимо: ≈201,864–500 мм", form.LengthRangeText);
            form.LengthText = "201,864";
            Assert.False(form.BuildCommand.CanExecute(null));
            form.LengthText = "201,86443";
            Assert.True(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Смена подсказок без замены введённых L, N и T.</summary>
        [Fact]
        public void LengthAndCountHintsUpdateInBothDirections()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            Assert.Contains("от 5 до 6", form.SectionCountRangeText);
            Assert.Contains("201–500", form.LengthRangeText);

            form.LengthText = "200";
            Assert.Contains("от 2 до 5", form.SectionCountRangeText);
            Assert.Equal("6", form.SectionCountText);
            Assert.False(form.BuildCommand.CanExecute(null));

            form.SectionCountText = "2";
            Assert.Contains("200–209", form.LengthRangeText);
            Assert.Equal("95,5", form.SectionWidthText);
            Assert.True(form.BuildCommand.CanExecute(null));

            form.ThicknessText = "10";
            Assert.Contains("от 2 до 4", form.SectionCountRangeText);
            Assert.Contains("200–230", form.LengthRangeText);
            Assert.Equal("200", form.LengthText);
            form.BuildCommand.Execute(null);
            Assert.Equal(85m, Assert.Single(builder.Calls).SectionWidth);
        }

        /// <summary>Одно пояснение для двух подсвеченных полей.</summary>
        [Fact]
        public void LayoutErrorHighlightsBothInputsWithOneMessage()
        {
            var form = FilledForm(new MockBuilder());
            string length = nameof(form.LengthText);
            string count = nameof(form.SectionCountText);
            form.SectionCountText = "4";
            Assert.NotEmpty(form.GetErrors(length));
            Assert.NotEmpty(form.GetErrors(count));
            Assert.Contains("больше 100", form[length]);
            Assert.Empty(form[count]);

            form.SectionCountText = "1";
            Assert.Empty(form.GetErrors(length));
            Assert.Contains("от 5 до 6", form[count]);

            form.SectionCountText = "5";
            Assert.Empty(form.GetErrors(length));
            Assert.Empty(form.GetErrors(count));
            Assert.True(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Ошибка снимается при исправлении значения.</summary>
        [Fact]
        public void ErrorClearsWhenCorrected()
        {
            var form = new MainViewModel(new MockBuilder());
            form.LengthText = "abc";
            Assert.Single(
                form.GetErrors(nameof(form.LengthText)).Cast<string>());
            Assert.Empty(form[nameof(form.WidthText)]);
            form.LengthText = "470";
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>
        /// Выключенная перегородка не участвует в валидации.
        /// </summary>
        [Fact]
        public void TurningOffDividerIgnoresInvalidHiddenValues()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            Assert.False(form.BuildCommand.CanExecute(null));
            form.DividedSectionText = "7";
            form.DividerOffsetText = "141";
            Assert.True(form.HasErrors);
            form.HasDivider = false;
            Assert.False(form.HasErrors);
            form.BuildCommand.Execute(null);
            var model = Assert.Single(builder.Calls);
            Assert.Null(model.DividedSection);
            Assert.Null(model.DividerOffset);
        }

        /// <summary>Передаёт построителю номер секции и смещение.</summary>
        /// <param name="section">Номер секции.</param>
        [Theory]
        [InlineData("1")]
        [InlineData("3")]
        [InlineData("6")]
        public void BuildPassesChosenSectionAndOffset(string section)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = section;
            form.DividerOffsetText = "70,25";
            form.BuildCommand.Execute(null);
            var model = Assert.Single(builder.Calls);
            Assert.Equal(section, $"{model.DividedSection}");
            Assert.Equal(70.25m, model.DividerOffset);
        }

        /// <summary>Сброс очищает форму, расчёт и подсветку.</summary>
        [Fact]
        public void ResetClearsInputAndCalculatedWidth()
        {
            var form = FilledForm(new MockBuilder());
            form.HasDivider = true;
            form.DividedSectionText = "1";
            form.DividerOffsetText = "bad";
            form.ResetCommand.Execute(null);
            Assert.False(form.HasDivider);
            Assert.Empty(form.DividedSectionText);
            Assert.Empty(form.DividerOffsetText);
            Assert.Empty(form.SectionWidthText);
            Assert.Empty(form.LengthText);
            Assert.Empty(form.WidthText);
            Assert.Empty(form.HeightText);
            Assert.Empty(form.ThicknessText);
            Assert.Empty(form.SectionCountText);
            Assert.False(form.HasErrors);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Ошибка построения снимает блокировку команд.</summary>
        /// <returns>Задача проверки завершения команды.</returns>
        [Fact]
        public async Task BusyBlocksRepeatCommandsAndRecoversAfterFailure()
        {
            var pending = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var builder = new MockBuilder { Result = pending.Task };
            var form = FilledForm(builder);
            var finished = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            form.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(form.IsBusy) && !form.IsBusy)
                {
                    finished.TrySetResult();
                }
            };
            form.BuildCommand.Execute(null);
            Assert.True(form.IsBusy);
            Assert.False(form.ResetCommand.CanExecute(null));
            form.ResetCommand.Execute(null);
            Assert.Equal("470", form.LengthText);
            form.BuildCommand.Execute(null);
            Assert.Single(builder.Calls);
            pending.SetException(
                new InvalidOperationException("Сбой построителя"));
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains("Сбой построителя", form.StatusMessage);
            Assert.True(form.BuildCommand.CanExecute(null));
            builder.Result = Task.CompletedTask;
            form.LengthText = "441";
            form.BuildCommand.Execute(null);
            Assert.Equal(2, builder.Calls.Count);
            Assert.Equal(470m, builder.Calls[0].Length);
            Assert.Equal(441m, builder.Calls[1].Length);
            Assert.Equal("Модель построена.", form.StatusMessage);
        }

        /// <summary>Номер секции можно ввести до количества.</summary>
        [Fact]
        public void SectionIndexWaitsForValidCount()
        {
            var form = new MainViewModel(new MockBuilder())
            {
                HasDivider = true,
                DividedSectionText = "4",
                DividerOffsetText = "70",
            };

            Assert.Contains("укажите", form.DividedSectionRangeText);
            Assert.Empty(form[nameof(form.DividedSectionText)]);
            Assert.False(form.BuildCommand.CanExecute(null));
            form.SectionCountText = "3";
            Assert.Contains("от 1 до 3", form.DividedSectionRangeText);
            Assert.NotEmpty(form[nameof(form.DividedSectionText)]);
            form.SectionCountText = "4";
            Assert.Contains("от 1 до 4", form.DividedSectionRangeText);
            Assert.Empty(form[nameof(form.DividedSectionText)]);
        }

        /// <summary>Смена размеров пересчитывает положение границы.</summary>
        [Fact]
        public void OffsetRevalidatesOnWidthAndThicknessChange()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = "6";
            form.DividerOffsetText = "140,9999";
            Assert.True(form.BuildCommand.CanExecute(null));
            Assert.Contains("141", form.DividerRangeText);

            form.WidthText = "149";
            Assert.False(form.BuildCommand.CanExecute(null));
            Assert.Contains("140", form.DividerRangeText);
            form.WidthText = "150";
            form.ThicknessText = "4";
            Assert.Contains("138", form.DividerRangeText);
            form.BuildCommand.Execute(null);
            Assert.Empty(builder.Calls);

            form.DividerOffsetText = "137,999";
            form.BuildCommand.Execute(null);
            var built = Assert.Single(builder.Calls);
            Assert.Equal(4m, built.Thickness);
            Assert.Equal(137.999m, built.DividerOffset);
        }

        /// <summary>Оба поля перегородки обязательны.</summary>
        /// <param name="index">Номер секции.</param>
        /// <param name="offset">Расстояние до перегородки.</param>
        [Theory]
        [InlineData("", "10")]
        [InlineData("1", "")]
        [InlineData("1,5", "10")]
        [InlineData("1", "abc")]
        [InlineData("2", "0")]
        [InlineData("2", "141")]
        public void InvalidDividerBlocksBuild(string index, string offset)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = index;
            form.DividerOffsetText = offset;
            form.BuildCommand.Execute(null);

            Assert.Empty(builder.Calls);
            Assert.False(form.BuildCommand.CanExecute(null));
        }

        /// <summary>Усечение до 100 мм не отменяет проверку.</summary>
        [Fact]
        public void DisplayCannotMakeOversizedSectionValid()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.SectionCountText = "2";
            form.LengthText = "209.0001";

            Assert.Equal("100", form.SectionWidthText);
            Assert.Contains("больше 100", form[nameof(form.LengthText)]);
            form.BuildCommand.Execute(null);
            Assert.Empty(builder.Calls);

            form.LengthText = "209";
            form.BuildCommand.Execute(null);
            Assert.Single(builder.Calls);
        }

        /// <summary>Без построителя форму запустить нельзя.</summary>
        [Fact]
        public void ConstructorRequiresBuilder()
        {
            Assert.Throws<ArgumentNullException>(
                () => new MainViewModel(null!));
        }

        /// <summary>
        /// Проверяет уведомления, которые WPF получает без нажатия кнопок.
        /// </summary>
        [Fact]
        public void ChangingWidthNotifiesErrorsAndCommand()
        {
            var form = FilledForm(new MockBuilder());
            string? changed = null;
            bool? canBuild = null;
            form.ErrorsChanged += (_, args) => changed = args.PropertyName;
            form.BuildCommand.CanExecuteChanged += (_, _) =>
                canBuild = form.BuildCommand.CanExecute(null);

            form.WidthText = "99";
            Assert.Equal(nameof(form.WidthText), changed);
            Assert.False(canBuild);
            Assert.Empty(form.GetErrors(null));
            Assert.Empty(form.GetErrors(nameof(form.LengthText)));

            changed = null;
            form.WidthText = "100";
            Assert.Equal(nameof(form.WidthText), changed);
            Assert.True(canBuild);
            Assert.Empty(form.GetErrors(nameof(form.WidthText)));
        }

        /// <summary>
        /// После снятия фокуса с поля команда получает окончательный ввод.
        /// </summary>
        [Fact]
        public void InvalidFinalEditCancelsBuildAndReleasesForm()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(form.IsBusy) && form.IsBusy)
                {
                    form.WidthText = "0";
                }
            };

            form.BuildCommand.Execute(null);

            Assert.Empty(builder.Calls);
            Assert.False(form.IsBusy);
            Assert.True(form.HasErrors);
            Assert.True(form.ResetCommand.CanExecute(null));
        }

        /// <summary>Заполняет только пользовательские поля формы.</summary>
        /// <param name="builder">Мок для записи запросов построения.</param>
        /// <returns>Форма с шестью равными секциями.</returns>
        private static MainViewModel FilledForm(MockBuilder builder)
        {
            return new MainViewModel(builder)
            {
                LengthText = "470",
                WidthText = "150",
                HeightText = "100",
                ThicknessText = "3",
                SectionCountText = "6",
            };
        }
    }
}
