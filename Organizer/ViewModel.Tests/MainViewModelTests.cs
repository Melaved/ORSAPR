namespace ViewModel.Tests
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using NUnit.Framework;

    /// <summary>
    /// Проверки ввода и команд с заменой построителя КОМПАС.
    /// </summary>
    [TestFixture]
    public sealed class MainViewModelTests
    {
        /// <summary>Проверяет состояние только что открытой формы.</summary>
        [Test]
        public void EmptyFormHasNoParametersOrErrors()
        {
            var form = new MainViewModel(new MockBuilder());
            Assert.That(form.LengthText, Is.Empty);
            Assert.That(form.WidthText, Is.Empty);
            Assert.That(form.HeightText, Is.Empty);
            Assert.That(form.ThicknessText, Is.Empty);
            Assert.That(form.SectionCountText, Is.Empty);
            Assert.That(form.SectionWidthText, Is.Empty);
            Assert.That(
                form.LengthRangeText,
                Is.EqualTo("Допустимо: 200–500 мм"));
            Assert.That(
                form.WidthRangeText,
                Is.EqualTo("Допустимо: 100–250 мм"));
            Assert.That(
                form.HeightRangeText,
                Is.EqualTo("Допустимо: 50–150 мм"));
            Assert.That(
                form.ThicknessRangeText,
                Is.EqualTo("Допустимо: 3–10 мм"));
            Assert.That(
                form.SectionWidthRangeText,
                Is.EqualTo("Допустимо: 30–100 мм"));
            Assert.That(
                form.SectionCountRangeText,
                Does.Contain("от 2 до 6"));
            Assert.That(form.HasDivider, Is.False);
            Assert.That(form.HasErrors, Is.False);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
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
        [TestCase(200, 100, 50, 3.0, 2, "95,5")]
        [TestCase(350, 175, 100, 6.5, 4, "79,375")]
        [TestCase(500, 250, 150, 10.0, 6, "71,666")]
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

            Assert.That(form.SectionWidthText, Is.EqualTo(shown));
            form.BuildCommand.Execute(null);

            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            var model = builder.Calls[0];
            Assert.That(model.Length, Is.EqualTo((decimal)length));
            Assert.That(model.Width, Is.EqualTo((decimal)width));
            Assert.That(model.Height, Is.EqualTo((decimal)height));
            Assert.That(model.Thickness, Is.EqualTo((decimal)thickness));
            Assert.That(model.SectionCount, Is.EqualTo(count));
            Assert.That(model.GetDividerBounds(), Is.Null);
        }

        /// <summary>
        /// Отображение усекается, а построитель получает полный размер.
        /// </summary>
        /// <param name="length">Наружная длина.</param>
        /// <param name="shown">Ожидаемый текст ширины.</param>
        [TestCase("470,01", "74,835")]
        [TestCase("470.02", "74,836")]
        [TestCase("470", "74,833")]
        public void DisplayTruncatesButBuildUsesFullWidth(
            string length,
            string shown)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.LengthText = length;
            Assert.That(form.SectionWidthText, Is.EqualTo(shown));
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            var model = builder.Calls[0];
            Assert.That(
                model.SectionWidth,
                Is.EqualTo((model.Length - 21) / 6));
            Assert.That(form.StatusMessage, Is.EqualTo("Модель построена."));
        }

        /// <summary>
        /// Ошибочное количество секций блокирует построение.
        /// </summary>
        /// <param name="text">Введённый текст.</param>
        [TestCase("oops")]
        [TestCase("4.5")]
        [TestCase("7")]
        [TestCase("+6")]
        [TestCase(" 6")]
        [TestCase("06")]
        public void InvalidCountPreventsBuild(string text)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.SectionCountText = text;
            Assert.That(form.HasErrors, Is.True);
            Assert.That(form.SectionWidthText, Is.Empty);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Is.Empty);
        }

        /// <summary>Точная граница при толщине с двумя знаками.</summary>
        [Test]
        public void LengthHintMatchesExactLimit()
        {
            var form = FilledForm(new MockBuilder());
            form.ThicknessText = "3,12";
            Assert.That(
                form.LengthRangeText,
                Is.EqualTo("Допустимо: 201,84–500 мм"));
            form.LengthText = "201,83";
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            form.LengthText = "201,84";
            Assert.That(form.BuildCommand.CanExecute(null), Is.True);
        }

        /// <summary>При ошибке размер не подменяется.</summary>
        /// <param name="text">Неподходящий размер корпуса.</param>
        [TestCase("209,0001")]
        [TestCase("300.001")]
        [TestCase("300.00000000000000000000000000001")]
        [TestCase("300,")]
        [TestCase("300..1")]
        [TestCase("3e2")]
        [TestCase("300 мм")]
        [TestCase(" 300")]
        [TestCase("+300")]
        [TestCase("300\n")]
        public void InvalidSizeIsNeverRounded(string text)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.SectionCountText = "4";
            form.LengthText = text;
            Assert.That(form.LengthText, Is.EqualTo(text));
            Assert.That(form[nameof(form.LengthText)], Does.Contain("двух"));
            Assert.That(form.SectionWidthText, Is.Empty);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Is.Empty);

            form.LengthText = "300,01";
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            Assert.That(builder.Calls[0].Length, Is.EqualTo(300.01m));
        }

        /// <summary>Смена подсказок без замены введённых L, N и T.</summary>
        [Test]
        public void LengthAndCountHintsUpdateInBothDirections()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            Assert.That(
                form.SectionCountRangeText,
                Does.Contain("от 5 до 6"));
            Assert.That(form.LengthRangeText, Does.Contain("201–500"));

            form.LengthText = "200";
            Assert.That(
                form.SectionCountRangeText,
                Does.Contain("от 2 до 5"));
            Assert.That(form.SectionCountText, Is.EqualTo("6"));
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);

            form.SectionCountText = "2";
            Assert.That(form.LengthRangeText, Does.Contain("200–209"));
            Assert.That(form.SectionWidthText, Is.EqualTo("95,5"));
            Assert.That(form.BuildCommand.CanExecute(null), Is.True);

            form.ThicknessText = "10";
            Assert.That(
                form.SectionCountRangeText,
                Does.Contain("от 2 до 4"));
            Assert.That(form.LengthRangeText, Does.Contain("200–230"));
            Assert.That(form.LengthText, Is.EqualTo("200"));
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            Assert.That(builder.Calls[0].SectionWidth, Is.EqualTo(85m));
        }

        /// <summary>Одно пояснение для двух подсвеченных полей.</summary>
        [Test]
        public void LayoutErrorHighlightsBothInputsWithOneMessage()
        {
            var form = FilledForm(new MockBuilder());
            string length = nameof(form.LengthText);
            string count = nameof(form.SectionCountText);
            form.SectionCountText = "4";
            Assert.That(form.GetErrors(length), Is.Not.Empty);
            Assert.That(form.GetErrors(count), Is.Not.Empty);
            Assert.That(form[length], Does.Contain("больше 100"));
            Assert.That(form[count], Is.Empty);

            form.SectionCountText = "1";
            Assert.That(form.GetErrors(length), Is.Empty);
            Assert.That(form[count], Does.Contain("от 5 до 6"));

            form.SectionCountText = "5";
            Assert.That(form.GetErrors(length), Is.Empty);
            Assert.That(form.GetErrors(count), Is.Empty);
            Assert.That(form.BuildCommand.CanExecute(null), Is.True);
        }

        /// <summary>Ошибка снимается при исправлении значения.</summary>
        [Test]
        public void ErrorClearsWhenCorrected()
        {
            var form = new MainViewModel(new MockBuilder());
            form.LengthText = "abc";
            Assert.That(
                form.GetErrors(nameof(form.LengthText)).Cast<string>(),
                Has.Exactly(1).Items);
            Assert.That(form[nameof(form.WidthText)], Is.Empty);
            form.LengthText = "470";
            Assert.That(form.HasErrors, Is.False);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
        }

        /// <summary>
        /// Выключенная перегородка не участвует в валидации.
        /// </summary>
        [Test]
        public void TurningOffDividerIgnoresInvalidHiddenValues()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            form.DividedSectionText = "7";
            form.DividerOffsetText = "141";
            Assert.That(form.HasErrors, Is.True);
            form.HasDivider = false;
            Assert.That(form.HasErrors, Is.False);
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            var model = builder.Calls[0];
            Assert.That(model.DividedSection, Is.Null);
            Assert.That(model.DividerOffset, Is.Null);
        }

        /// <summary>Передаёт построителю номер секции и смещение.</summary>
        /// <param name="section">Номер секции.</param>
        [TestCase("1")]
        [TestCase("3")]
        [TestCase("6")]
        public void BuildPassesChosenSectionAndOffset(string section)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = section;
            form.DividerOffsetText = "70,25";
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            var model = builder.Calls[0];
            Assert.That($"{model.DividedSection}", Is.EqualTo(section));
            Assert.That(model.DividerOffset, Is.EqualTo(70.25m));
        }

        /// <summary>Сброс очищает форму, расчёт и подсветку.</summary>
        [Test]
        public void ResetClearsInputAndCalculatedWidth()
        {
            var form = FilledForm(new MockBuilder());
            form.HasDivider = true;
            form.DividedSectionText = "1";
            form.DividerOffsetText = "bad";
            form.ResetCommand.Execute(null);
            Assert.That(form.HasDivider, Is.False);
            Assert.That(form.DividedSectionText, Is.Empty);
            Assert.That(form.DividerOffsetText, Is.Empty);
            Assert.That(form.SectionWidthText, Is.Empty);
            Assert.That(form.LengthText, Is.Empty);
            Assert.That(form.WidthText, Is.Empty);
            Assert.That(form.HeightText, Is.Empty);
            Assert.That(form.ThicknessText, Is.Empty);
            Assert.That(form.SectionCountText, Is.Empty);
            Assert.That(form.HasErrors, Is.False);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
        }

        /// <summary>Ошибка построения снимает блокировку команд.</summary>
        /// <returns>Задача проверки завершения команды.</returns>
        [Test]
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
            Assert.That(form.IsBusy, Is.True);
            Assert.That(form.ResetCommand.CanExecute(null), Is.False);
            form.ResetCommand.Execute(null);
            Assert.That(form.LengthText, Is.EqualTo("470"));
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            pending.SetException(
                new InvalidOperationException("Сбой построителя"));
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(form.StatusMessage, Does.Contain("Сбой построителя"));
            Assert.That(form.BuildCommand.CanExecute(null), Is.True);
            builder.Result = Task.CompletedTask;
            form.LengthText = "441";
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(2));
            Assert.That(builder.Calls[0].Length, Is.EqualTo(470m));
            Assert.That(builder.Calls[1].Length, Is.EqualTo(441m));
            Assert.That(form.StatusMessage, Is.EqualTo("Модель построена."));
        }

        /// <summary>Номер секции можно ввести до количества.</summary>
        [Test]
        public void SectionIndexWaitsForValidCount()
        {
            var form = new MainViewModel(new MockBuilder())
            {
                HasDivider = true,
                DividedSectionText = "4",
                DividerOffsetText = "70",
            };

            Assert.That(
                form.DividedSectionRangeText,
                Does.Contain("укажите"));
            Assert.That(form[nameof(form.DividedSectionText)], Is.Empty);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            form.SectionCountText = "3";
            Assert.That(
                form.DividedSectionRangeText,
                Does.Contain("от 1 до 3"));
            Assert.That(form[nameof(form.DividedSectionText)], Is.Not.Empty);
            form.SectionCountText = "4";
            Assert.That(
                form.DividedSectionRangeText,
                Does.Contain("от 1 до 4"));
            Assert.That(form[nameof(form.DividedSectionText)], Is.Empty);
        }

        /// <summary>Смена размеров пересчитывает положение границы.</summary>
        [Test]
        public void OffsetRevalidatesOnWidthAndThicknessChange()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = "6";
            form.DividerOffsetText = "140,99";
            Assert.That(form.BuildCommand.CanExecute(null), Is.True);
            Assert.That(form.DividerRangeText, Does.Contain("141"));

            form.WidthText = "149";
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
            Assert.That(form.DividerRangeText, Does.Contain("140"));
            form.WidthText = "150";
            form.ThicknessText = "4";
            Assert.That(form.DividerRangeText, Does.Contain("138"));
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Is.Empty);

            form.DividerOffsetText = "137,99";
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
            var built = builder.Calls[0];
            Assert.That(built.Thickness, Is.EqualTo(4m));
            Assert.That(built.DividerOffset, Is.EqualTo(137.99m));
        }

        /// <summary>Оба поля перегородки обязательны.</summary>
        /// <param name="index">Номер секции.</param>
        /// <param name="offset">Расстояние до перегородки.</param>
        [TestCase("", "10")]
        [TestCase("1", "")]
        [TestCase("1,5", "10")]
        [TestCase("1", "abc")]
        [TestCase("2", "0")]
        [TestCase("2", "141")]
        [TestCase("1", "70,251")]
        [TestCase("+1", "70")]
        public void InvalidDividerBlocksBuild(string index, string offset)
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.HasDivider = true;
            form.DividedSectionText = index;
            form.DividerOffsetText = offset;
            form.BuildCommand.Execute(null);

            Assert.That(builder.Calls, Is.Empty);
            Assert.That(form.BuildCommand.CanExecute(null), Is.False);
        }

        /// <summary>Ширина выше 100 мм блокирует построение.</summary>
        [Test]
        public void OversizedSectionPreventsBuild()
        {
            var builder = new MockBuilder();
            var form = FilledForm(builder);
            form.SectionCountText = "2";
            form.LengthText = "209.01";

            Assert.That(form.SectionWidthText, Is.EqualTo("100,005"));
            Assert.That(
                form[nameof(form.LengthText)],
                Does.Contain("больше 100"));
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Is.Empty);

            form.LengthText = "209";
            form.BuildCommand.Execute(null);
            Assert.That(builder.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>Без построителя форму запустить нельзя.</summary>
        [Test]
        public void ConstructorRequiresBuilder()
        {
            Assert.Throws<ArgumentNullException>(
                () => new MainViewModel(null!));
        }

        /// <summary>
        /// Проверяет уведомления, которые WPF получает без нажатия кнопок.
        /// </summary>
        [Test]
        public void ChangingWidthNotifiesErrorsAndCommand()
        {
            var form = FilledForm(new MockBuilder());
            string? changed = null;
            bool? canBuild = null;
            form.ErrorsChanged += (_, args) => changed = args.PropertyName;
            form.BuildCommand.CanExecuteChanged += (_, _) =>
                canBuild = form.BuildCommand.CanExecute(null);

            form.WidthText = "99";
            Assert.That(changed, Is.EqualTo(nameof(form.WidthText)));
            Assert.That(canBuild, Is.False);
            Assert.That(form.GetErrors(null), Is.Empty);
            Assert.That(form.GetErrors(nameof(form.LengthText)), Is.Empty);

            changed = null;
            form.WidthText = "100";
            Assert.That(changed, Is.EqualTo(nameof(form.WidthText)));
            Assert.That(canBuild, Is.True);
            Assert.That(form.GetErrors(nameof(form.WidthText)), Is.Empty);
        }

        /// <summary>
        /// После снятия фокуса с поля команда получает окончательный ввод.
        /// </summary>
        [Test]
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

            Assert.That(builder.Calls, Is.Empty);
            Assert.That(form.IsBusy, Is.False);
            Assert.That(form.HasErrors, Is.True);
            Assert.That(form.ResetCommand.CanExecute(null), Is.True);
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
