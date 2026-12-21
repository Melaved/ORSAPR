namespace ViewModel
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Windows.Input;

    using Core;

    /// <summary>
    /// Текст полей ввода, зависимые диапазоны и команды главного окна.
    /// </summary>
    public sealed class MainViewModel
        : INotifyPropertyChanged, INotifyDataErrorInfo
    {
        /// <summary>Масштаб для усечения размеров до тысячных мм.</summary>
        private const decimal DisplayScale = 1000m;

        /// <summary>Культура вывода размеров с десятичной запятой.</summary>
        private static readonly CultureInfo _russianCulture =
            CultureInfo.GetCultureInfo("ru-RU");

        /// <summary>Имена свойств модели и связанных с ними полей.</summary>
        private static readonly Dictionary<string, string> _fields =
            new Dictionary<string, string>
            {
                [nameof(OrganizerParameters.Length)] = nameof(LengthText),
                [nameof(OrganizerParameters.Width)] = nameof(WidthText),
                [nameof(OrganizerParameters.Height)] = nameof(HeightText),
                [nameof(OrganizerParameters.Thickness)] =
                    nameof(ThicknessText),
                [nameof(OrganizerParameters.SectionCount)] =
                    nameof(SectionCountText),
                [nameof(OrganizerParameters.DividedSection)] =
                    nameof(DividedSectionText),
                [nameof(OrganizerParameters.DividerOffset)] =
                    nameof(DividerOffsetText),
            };

        /// <summary>Построитель, переданный при создании формы.</summary>
        private readonly IOrganizerBuilder _builder;

        /// <summary>Построение по проверенным параметрам.</summary>
        private readonly FormCommand _buildCommand;

        /// <summary>Возврат к пустой форме.</summary>
        private readonly FormCommand _resetCommand;

        /// <summary>Поля, в которые пользователь уже вводил данные.</summary>
        private readonly HashSet<string> _editedFields =
            new HashSet<string>();

        /// <summary>Ошибки, которые нужно показать в окне.</summary>
        private Dictionary<string, string> _errors =
            new Dictionary<string, string>();

        /// <summary>Проверенный набор для ближайшего построения.</summary>
        private OrganizerParameters? _parameters;

        /// <summary>Ввод наружной длины до преобразования в число.</summary>
        private string _lengthText = string.Empty;

        /// <summary>Ввод наружной ширины корпуса.</summary>
        private string _widthText = string.Empty;

        /// <summary>Ввод наружной высоты вместе с основанием.</summary>
        private string _heightText = string.Empty;

        /// <summary>Ввод общей толщины элементов.</summary>
        private string _thicknessText = string.Empty;

        /// <summary>Ввод количества основных секций.</summary>
        private string _sectionCountText = string.Empty;

        /// <summary>Включено ли разделение выбранной секции.</summary>
        private bool _hasDivider;

        /// <summary>Ввод номера разделяемой секции.</summary>
        private string _dividedSectionText = string.Empty;

        /// <summary>Ввод отступа поперечной перегородки.</summary>
        private string _dividerOffsetText = string.Empty;

        /// <summary>Текущий текст строки состояния окна.</summary>
        private string _statusMessage = string.Empty;

        /// <summary>
        /// Создаёт команды и подготавливает форму к вводу размеров.
        /// </summary>
        /// <param name="builder">
        /// Построитель, используемый командой формы.
        /// </param>
        public MainViewModel(IOrganizerBuilder builder)
        {
            _builder =
                builder ?? throw new ArgumentNullException(nameof(builder));
            _buildCommand = new FormCommand(BuildModel, CanBuild);
            _resetCommand = new FormCommand(ResetParameters, () => !IsBusy);
            UpdateValidation();
        }

        /// <summary>
        /// Уведомляет окно об изменении значения, используемого в привязке.
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>
        /// Сообщает окну, для какого поля изменился результат проверки.
        /// </summary>
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

        /// <summary>Введённый текст наружной длины L в миллиметрах.</summary>
        public string LengthText
        {
            get => _lengthText;
            set => SetInput(ref _lengthText, value);
        }

        /// <summary>
        /// Введённый текст наружной ширины W в миллиметрах.
        /// </summary>
        public string WidthText
        {
            get => _widthText;
            set => SetInput(ref _widthText, value);
        }

        /// <summary>
        /// Введённый текст наружной высоты H в миллиметрах.
        /// </summary>
        public string HeightText
        {
            get => _heightText;
            set => SetInput(ref _heightText, value);
        }

        /// <summary>
        /// Введённый текст толщины основания, стенок и перегородок T в
        /// миллиметрах.
        /// </summary>
        public string ThicknessText
        {
            get => _thicknessText;
            set => SetInput(ref _thicknessText, value);
        }

        /// <summary>Введённый текст количества секций N.</summary>
        public string SectionCountText
        {
            get => _sectionCountText;
            set => SetInput(ref _sectionCountText, value);
        }

        /// <summary>
        /// Ширина равных секций для отображения в миллиметрах.
        /// </summary>
        public string SectionWidthText { get; private set; } = string.Empty;

        /// <summary>Допустимый диапазон длины корпуса.</summary>
        public string LengthRangeText { get; private set; } = string.Empty;

        /// <summary>Ограничения наружной ширины.</summary>
        public string WidthRangeText { get; } = FormatRange(
            OrganizerParameters.MinWidth,
            OrganizerParameters.MaxWidth);

        /// <summary>Ограничения наружной высоты.</summary>
        public string HeightRangeText { get; } = FormatRange(
            OrganizerParameters.MinHeight,
            OrganizerParameters.MaxHeight);

        /// <summary>Ограничения толщины элементов.</summary>
        public string ThicknessRangeText { get; } = FormatRange(
            OrganizerParameters.MinThickness,
            OrganizerParameters.MaxThickness);

        /// <summary>Допустимое число секций при заданных L и T.</summary>
        public string SectionCountRangeText { get; private set; } =
            string.Empty;

        /// <summary>Ограничения расчётной ширины каждой секции.</summary>
        public string SectionWidthRangeText { get; } = FormatRange(
            OrganizerParameters.MinSectionWidth,
            OrganizerParameters.MaxSectionWidth);

        /// <summary>Номера секций с учётом текущего значения N.</summary>
        public string DividedSectionRangeText { get; private set; } =
            string.Empty;

        /// <summary>Ограничение отступа по ширине и толщине.</summary>
        public string DividerRangeText { get; private set; } = string.Empty;

        /// <summary>Включает поперечную перегородку в одной секции.</summary>
        public bool HasDivider
        {
            get => _hasDivider;
            set
            {
                if (_hasDivider != value)
                {
                    _hasDivider = value;
                    OnPropertyChanged();
                    UpdateValidation();
                }
            }
        }

        /// <summary>Номер секции с поперечной перегородкой.</summary>
        public string DividedSectionText
        {
            get => _dividedSectionText;
            set => SetInput(ref _dividedSectionText, value);
        }

        /// <summary>Расстояние от передней стенки до перегородки.</summary>
        public string DividerOffsetText
        {
            get => _dividerOffsetText;
            set => SetInput(ref _dividerOffsetText, value);
        }

        /// <summary>
        /// Подсказка по заполнению формы или сообщение о ходе и результате
        /// построения.
        /// </summary>
        public string StatusMessage
        {
            get => _statusMessage;
            private set
            {
                _statusMessage = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Показывает, есть ли ошибки, отображаемые у отредактированных
        /// полей.
        /// </summary>
        /// <remarks>
        /// Пустые поля при запуске не подсвечиваются. Для построения нужны
        /// все размеры.
        /// </remarks>
        public bool HasErrors => _errors.Count != 0;

        /// <summary>
        /// Команда построения органайзера по текущим параметрам.
        /// </summary>
        public ICommand BuildCommand => _buildCommand;

        /// <summary>
        /// Команда очистки полей ввода и связанных с ними ошибок.
        /// </summary>
        public ICommand ResetCommand => _resetCommand;

        /// <summary>
        /// Показывает, выполняется ли построение в КОМПАС-3D.
        /// </summary>
        public bool IsBusy { get; private set; }

        /// <summary>
        /// Возвращает пояснение для вывода рядом с полем формы.
        /// </summary>
        /// <param name="field">
        /// Имя строкового свойства ввода, например LengthText.
        /// </param>
        public string this[string field]
        {
            get
            {
                string? message = _errors.GetValueOrDefault(field);

                // Общая ошибка подсвечивает L и N через GetErrors,
                // но в тексте формы выводится один раз под длиной.
                if (field == nameof(SectionCountText)
                    && message == _errors.GetValueOrDefault(
                        nameof(LengthText)))
                {
                    return string.Empty;
                }

                return message ?? string.Empty;
            }
        }

        /// <summary>
        /// Возвращает ошибки поля для механизма валидации WPF.
        /// </summary>
        /// <param name="propertyName">
        /// Имя свойства, к которому привязано поле ввода.
        /// </param>
        /// <returns>
        /// Коллекция с сообщением поля. При отсутствии ошибки или имени
        /// свойства коллекция пуста.
        /// </returns>
        public IEnumerable GetErrors(string? propertyName)
        {
            return propertyName != null
                && _errors.TryGetValue(propertyName, out string? message)
                ? new[] { message } : Array.Empty<string>();
        }

        /// <summary>Отбрасывает знаки после тысячных для вывода.</summary>
        /// <param name="value">Расчётный размер в миллиметрах.</param>
        /// <param name="markApproximate">Отмечать усечённую границу.</param>
        /// <returns>Размер с десятичной запятой.</returns>
        private static string FormatSize(
            decimal value,
            bool markApproximate = false)
        {
            decimal truncated =
                decimal.Truncate(value * DisplayScale) / DisplayScale;
            string prefix = markApproximate && truncated != value
                ? "≈" : string.Empty;
            return string.Create(_russianCulture, $"{prefix}{truncated}");
        }

        /// <summary>Показывает границы размеров в миллиметрах.</summary>
        /// <param name="minimum">Нижняя включительная граница.</param>
        /// <param name="maximum">Верхняя включительная граница.</param>
        /// <returns>Подсказка для поля размера.</returns>
        private static string FormatRange(decimal minimum, decimal maximum)
        {
            string min = FormatSize(minimum, markApproximate: true);
            string max = FormatSize(maximum, markApproximate: true);
            return $"Допустимо: {min}–{max} мм";
        }

        /// <summary>
        /// Сохраняет изменённый текст, отмечает поле как отредактированное и
        /// запускает проверку.
        /// </summary>
        /// <param name="storage">Поле, в котором хранится строка.</param>
        /// <param name="value">Новый текст из окна.</param>
        /// <param name="field">Имя изменённого свойства.</param>
        private void SetInput(
            ref string storage,
            string value,
            [CallerMemberName] string field = "")
        {
            if (storage == value)
            {
                return;
            }

            _editedFields.Add(field);
            storage = value;
            OnPropertyChanged(field);
            UpdateValidation();
        }

        /// <summary>
        /// Очищает поля, снимает подсветку и обновляет доступность
        /// построения.
        /// </summary>
        private void ResetParameters()
        {
            _editedFields.Clear();
            _lengthText = string.Empty;
            _widthText = string.Empty;
            _heightText = string.Empty;
            _thicknessText = string.Empty;
            _sectionCountText = string.Empty;
            _dividedSectionText = string.Empty;
            _dividerOffsetText = string.Empty;
            _hasDivider = false;
            OnPropertyChanged(nameof(HasDivider));
            foreach (string field in _fields.Values)
            {
                OnPropertyChanged(field);
            }

            UpdateValidation();
        }

        /// <summary>
        /// Собирает ошибки ввода и геометрии, обновляет подсветку, диапазоны
        /// и кнопку построения.
        /// </summary>
        /// <remarks>
        /// Числовые параметры сохраняются после разбора всех обязательных
        /// полей. Размеры проверяет OrganizerParameters.Validate().
        /// </remarks>
        private void UpdateValidation()
        {
            var previous = _errors;
            _errors = new Dictionary<string, string>();
            bool complete = TryCreateParameters(out var input);

            var domainErrors = input.Validate();
            _parameters = complete && domainErrors.Count == 0 ? input : null;
            foreach (var error in domainErrors)
            {
                _errors.TryAdd(_fields[error.Key], error.Value);
            }

            // Пустое нетронутое поле отключает построение, но не
            // подсвечивается.
            foreach (string field in _fields.Values)
            {
                if (!_editedFields.Contains(field))
                {
                    _errors.Remove(field);
                }
            }

            foreach (string field in previous.Keys.Union(_errors.Keys))
            {
                if (previous.GetValueOrDefault(field)
                    != _errors.GetValueOrDefault(field))
                {
                    ErrorsChanged?.Invoke(
                        this,
                        new DataErrorsChangedEventArgs(field));
                }
            }

            UpdateHints(input);
            OnPropertyChanged(nameof(HasErrors));
            OnPropertyChanged("Item[]");
            if (HasErrors)
            {
                StatusMessage = string.Empty;
            }
            else
            {
                StatusMessage = complete
                    ? "Параметры заданы корректно. Готово к построению."
                    : "Введите обязательные параметры органайзера.";
            }

            _buildCommand.Refresh();
        }

        /// <summary>Обновляет подсказки и расчётную ширину.</summary>
        /// <param name="input">Размеры, разобранные из текста.</param>
        private void UpdateHints(OrganizerParameters input)
        {
            LengthRangeText = FormatRange(input.MinLength, input.MaxLength);

            var (min, max) = input.SectionCountRange;
            SectionCountRangeText =
                $"Допустимо: целое число от {min} до {max}";
            DividedSectionRangeText = input.HasValidSectionCount
                ? $"Допустимо: целое число от 1 до {input.SectionCount}"
                : "Сначала укажите количество секций N.";

            SectionWidthText = input.SectionWidth is decimal width
                ? FormatSize(width)
                : string.Empty;

            if (input.DividerOffsetLimit is decimal limit)
            {
                string upper = FormatSize(limit, markApproximate: true);
                DividerRangeText = $"Больше 0 и меньше {upper} мм";
            }
            else
            {
                DividerRangeText = "Для расчёта отступа укажите W и T.";
            }

            OnPropertyChanged(nameof(DividerRangeText));
            OnPropertyChanged(nameof(LengthRangeText));
            OnPropertyChanged(nameof(SectionCountRangeText));
            OnPropertyChanged(nameof(DividedSectionRangeText));
            OnPropertyChanged(nameof(SectionWidthText));
        }

        /// <summary>
        /// Читает размеры и включённые параметры перегородки.
        /// </summary>
        /// <param name="parameters">Параметры для проверки в Core.</param>
        /// <returns>Все обязательные поля содержат числа.</returns>
        private bool TryCreateParameters(out OrganizerParameters parameters)
        {
            const string sizeError = "введите число в миллиметрах.";
            parameters = new OrganizerParameters
            {
                Length = ReadMillimetres(
                    LengthText, nameof(LengthText), $"L: {sizeError}"),
                Width = ReadMillimetres(
                    WidthText, nameof(WidthText), $"W: {sizeError}"),
                Height = ReadMillimetres(
                    HeightText, nameof(HeightText), $"H: {sizeError}"),
                Thickness = ReadMillimetres(
                    ThicknessText, nameof(ThicknessText), $"T: {sizeError}"),
                SectionCount = ReadInteger(
                    SectionCountText,
                    nameof(SectionCountText),
                    "N: введите целое число."),
                DividedSection = HasDivider
                    ? ReadInteger(
                        DividedSectionText,
                        nameof(DividedSectionText),
                        "Номер секции должен быть целым числом.")
                    : null,
                DividerOffset = HasDivider
                    ? ReadMillimetres(
                        DividerOffsetText,
                        nameof(DividerOffsetText),
                        "Введите отступ в миллиметрах.")
                    : null,
            };
            return _errors.Count == 0;
        }

        /// <summary>Читает целое число из поля формы.</summary>
        /// <param name="text">Содержимое поля.</param>
        /// <param name="fieldName">Имя свойства ввода в окне.</param>
        /// <param name="errorMessage">Сообщение при ошибке ввода.</param>
        /// <returns>Число или ноль при ошибке ввода.</returns>
        private int ReadInteger(
            string text,
            string fieldName,
            string errorMessage)
        {
            if (int.TryParse(
                text,
                NumberStyles.Integer,
                _russianCulture,
                out int value))
            {
                return value;
            }

            _errors[fieldName] = errorMessage;
            return 0;
        }

        /// <summary>
        /// Читает миллиметры с точкой или запятой в качестве разделителя.
        /// </summary>
        /// <param name="text">Содержимое поля.</param>
        /// <param name="fieldName">Имя свойства ввода в окне.</param>
        /// <param name="errorMessage">Сообщение при ошибке ввода.</param>
        /// <returns>Размер или ноль при ошибке ввода.</returns>
        private decimal ReadMillimetres(
            string text,
            string fieldName,
            string errorMessage)
        {
            string normalized = text.Trim().Replace(',', '.');
            const NumberStyles style =
                NumberStyles.AllowLeadingSign
                    | NumberStyles.AllowDecimalPoint;
            if (decimal.TryParse(
                normalized,
                style,
                CultureInfo.InvariantCulture,
                out var value))
            {
                return value;
            }

            _errors[fieldName] = errorMessage;
            return 0;
        }

        /// <summary>
        /// Проверяет готовность формы к запуску построителя.
        /// </summary>
        /// <returns>
        /// true, если все параметры введены, проверка пройдена и построитель
        /// свободен.
        /// </returns>
        private bool CanBuild() =>
            _parameters != null && !HasErrors && !IsBusy;

        /// <summary>
        /// Повторно проверяет ввод, запускает построитель и сообщает о
        /// результате в строке состояния.
        /// </summary>
        private async void BuildModel()
        {
            SetBusy(true);
            try
            {
                // Отключение полей может завершить редактирование в WPF.
                UpdateValidation();
                if (_parameters is not { } parameters)
                {
                    return;
                }

                StatusMessage = "Идёт построение в КОМПАС-3D…";
                await _builder.BuildAsync(parameters);
                StatusMessage = "Модель построена.";
            }
            catch (Exception exception)
            {
                StatusMessage = $"Ошибка построения. {exception.Message}";
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>
        /// Обновляет состояние занятости и доступность команд формы.
        /// </summary>
        /// <param name="busy">true, пока идёт построение.</param>
        private void SetBusy(bool busy)
        {
            IsBusy = busy;
            OnPropertyChanged(nameof(IsBusy));
            _buildCommand.Refresh();
            _resetCommand.Refresh();
        }

        /// <summary>Уведомляет WPF об изменении свойства.</summary>
        /// <param name="name">
        /// Имя свойства или индексатора, значение которого следует
        /// перечитать.
        /// </param>
        private void OnPropertyChanged(
            [CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
