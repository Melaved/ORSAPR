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
    using Wrapper;

    /// <summary>Текст полей ввода, зависимые диапазоны и команды главного окна.</summary>
    public sealed class MainViewModel : INotifyPropertyChanged, INotifyDataErrorInfo
    {
        private static readonly CultureInfo _russian = CultureInfo.GetCultureInfo("ru-RU");

        private static readonly Dictionary<string, string> _fields = new()
        {
            ["L"] = nameof(LengthText),
            ["W"] = nameof(WidthText),
            ["H"] = nameof(HeightText),
            ["T"] = nameof(ThicknessText),
            ["N"] = nameof(SectionCountText),
            ["S"] = nameof(SectionWidthText),
        };

        private readonly OrganizerBuilder _builder = new();
        private readonly FormCommand _buildCommand;
        private readonly FormCommand _resetCommand;
        private readonly HashSet<string> _editedFields = new();
        private Dictionary<string, string> _errors = new();
        private OrganizerParameters? _parameters;
        private string _lengthText = string.Empty;
        private string _widthText = string.Empty;
        private string _heightText = string.Empty;
        private string _thicknessText = string.Empty;
        private string _sectionCountText = string.Empty;
        private string _sectionWidthText = string.Empty;
        private string _statusMessage = string.Empty;

        /// <summary>Создаёт команды и подготавливает форму к вводу шести параметров.</summary>
        public MainViewModel()
        {
            _buildCommand = new FormCommand(BuildModel, CanBuild);
            _resetCommand = new FormCommand(ResetParameters, () => !IsBusy);
            UpdateValidation();
        }

        /// <summary>Уведомляет окно об изменении значения, используемого в привязке.</summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Сообщает окну, для какого поля изменился результат проверки.</summary>
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

        /// <summary>Введённый текст наружной длины L в миллиметрах.</summary>
        public string LengthText
        {
            get => _lengthText;
            set => SetInput(ref _lengthText, value);
        }

        /// <summary>Введённый текст наружной ширины W в миллиметрах.</summary>
        public string WidthText
        {
            get => _widthText;
            set => SetInput(ref _widthText, value);
        }

        /// <summary>Введённый текст наружной высоты H в миллиметрах.</summary>
        public string HeightText
        {
            get => _heightText;
            set => SetInput(ref _heightText, value);
        }

        /// <summary>
        /// Введённый текст толщины основания, стенок и перегородок T в миллиметрах.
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

        /// <summary>Введённый текст внутренней ширины S первых N−1 секций в миллиметрах.</summary>
        public string SectionWidthText
        {
            get => _sectionWidthText;
            set => SetInput(ref _sectionWidthText, value);
        }

        /// <summary>Подсказка под полем L с границами длины для введённых N, S и T.</summary>
        public string LengthRangeText { get; private set; } = string.Empty;

        /// <summary>
        /// Подсказка под полем S с границами ширины секции для введённых L, N и T.
        /// </summary>
        public string SectionWidthRangeText { get; private set; } = string.Empty;

        /// <summary>
        /// Подсказка по заполнению формы или сообщение о ходе и результате построения.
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

        /// <summary>Показывает, есть ли ошибки, отображаемые у отредактированных полей.</summary>
        /// <remarks>
        /// У пустой исходной формы ошибок ещё нет. Построение доступно после ввода всех шести
        /// допустимых значений.
        /// </remarks>
        public bool HasErrors => _errors.Count != 0;

        /// <summary>Команда построения органайзера по текущим параметрам.</summary>
        public ICommand BuildCommand => _buildCommand;

        /// <summary>Команда очистки шести полей ввода и связанных с ними ошибок.</summary>
        public ICommand ResetCommand => _resetCommand;

        /// <summary>Показывает, выполняется ли построение в КОМПАС-3D.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Возвращает пояснение для вывода рядом с полем формы.</summary>
        /// <param name="field">Имя строкового свойства ввода, например LengthText.</param>
        /// <value>
        /// Текст ошибки или пустая строка. Общее пояснение для L и S выводится возле S.
        /// </value>
        public string this[string field]
        {
            get
            {
                if (!_errors.TryGetValue(field, out string? message))
                {
                    return string.Empty;
                }

                bool duplicate = field == nameof(LengthText)
                    && _errors.GetValueOrDefault(nameof(SectionWidthText)) == message;
                return duplicate ? string.Empty : message;
            }
        }

        /// <summary>Возвращает ошибки поля для механизма валидации WPF.</summary>
        /// <param name="propertyName">Имя свойства, к которому привязано поле ввода.</param>
        /// <returns>
        /// Коллекция с сообщением поля. При отсутствии ошибки или имени свойства коллекция пуста.
        /// </returns>
        public IEnumerable GetErrors(string? propertyName)
        {
            return propertyName != null && _errors.TryGetValue(propertyName, out string? message)
                ? new[] { message } : Array.Empty<string>();
        }

        /// <summary>
        /// Сохраняет изменённый текст, отмечает поле как отредактированное и запускает проверку.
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
        /// Очищает все шесть полей, снимает подсветку и обновляет доступность построения.
        /// </summary>
        private void ResetParameters()
        {
            _editedFields.Clear();
            _lengthText = string.Empty;
            _widthText = string.Empty;
            _heightText = string.Empty;
            _thicknessText = string.Empty;
            _sectionCountText = string.Empty;
            _sectionWidthText = string.Empty;
            foreach (string field in _fields.Values)
            {
                OnPropertyChanged(field);
            }

            UpdateValidation();
        }

        /// <summary>
        /// Собирает ошибки ввода и геометрии, обновляет подсветку, диапазоны и кнопку построения.
        /// </summary>
        /// <remarks>
        /// Числовые параметры сохраняются после разбора всех шести полей. Геометрическую
        /// допустимость набора проверяет OrganizerParameters.Validate().
        /// </remarks>
        private void UpdateValidation()
        {
            var previous = _errors;
            _errors = new Dictionary<string, string>();
            bool complete = TryCreateParameters(out var input);
            _parameters = complete ? input : null;
            var domainErrors = input.Validate();
            foreach (var error in domainErrors)
            {
                _errors.TryAdd(_fields[error.Key], error.Value);
            }

            // Пустое нетронутое поле отключает построение, но не подсвечивается.
            foreach (string field in _fields.Values)
            {
                if (!_editedFields.Contains(field))
                {
                    _errors.Remove(field);
                }
            }

            foreach (string field in previous.Keys.Union(_errors.Keys))
            {
                if (previous.GetValueOrDefault(field) != _errors.GetValueOrDefault(field))
                {
                    ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(field));
                }
            }

            bool wallsKnown = !domainErrors.ContainsKey("T") && !domainErrors.ContainsKey("N");
            string? lengthError = domainErrors.GetValueOrDefault("L");
            string? sectionError = domainErrors.GetValueOrDefault("S");
            // Общая ошибка совместимости L/S допускает расчёт границ для исправления.
            bool geometryError = lengthError != null && lengthError == sectionError;
            LengthRangeText = wallsKnown && (sectionError == null || geometryError)
                ? FormatRange(input.MinLength, input.MaxLength)
                : "200–500 мм. Зависимый диапазон пока не рассчитан.";
            SectionWidthRangeText = wallsKnown && (lengthError == null || geometryError)
                ? FormatRange(input.MinSectionWidth, input.MaxSectionWidth, input.Length)
                : "30–100 мм. Зависимый диапазон пока не рассчитан.";
            OnPropertyChanged(nameof(LengthRangeText));
            OnPropertyChanged(nameof(SectionWidthRangeText));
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
                    : "Введите все шесть параметров органайзера.";
            }
            _buildCommand.Refresh();
        }

        /// <summary>Преобразует шесть строк формы в числовые параметры.</summary>
        /// <param name="parameters">
        /// Набор для расчёта подсказок, в том числе при частично заполненной форме.
        /// </param>
        /// <returns>
        /// true, если все шесть строк удалось разобрать. Геометрия проверяется отдельно.
        /// </returns>
        private bool TryCreateParameters(out OrganizerParameters parameters)
        {
            double length = ReadMillimetres(LengthText, "L");
            double width = ReadMillimetres(WidthText, "W");
            double height = ReadMillimetres(HeightText, "H");
            double thickness = ReadMillimetres(ThicknessText, "T");
            double sectionWidth = ReadMillimetres(SectionWidthText, "S");
            if (!int.TryParse(SectionCountText, NumberStyles.Integer, _russian, out int count))
            {
                _errors[nameof(SectionCountText)] = "N: введите целое число от 2 до 6.";
            }

            parameters = new OrganizerParameters
            {
                Length = length,
                Width = width,
                Height = height,
                Thickness = thickness,
                SectionCount = count,
                SectionWidth = sectionWidth,
            };
            return _errors.Count == 0;
        }

        /// <summary>Разбирает размер в миллиметрах и записывает ошибку поля при неудаче.</summary>
        /// <param name="text">
        /// Текст размера с точкой или запятой в качестве десятичного разделителя.
        /// </param>
        /// <param name="symbol">Обозначение поля из ТЗ.</param>
        /// <returns>Конечное число при успешном разборе, иначе NaN.</returns>
        private double ReadMillimetres(string text, string symbol)
        {
            // Разрешены запятая и точка; пробел не считается разделителем тысяч.
            string normalized = text.Trim().Replace(',', '.');
            const NumberStyles style =
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            if (double.TryParse(normalized, style, CultureInfo.InvariantCulture, out double value)
                && double.IsFinite(value))
            {
                return value;
            }

            _errors[_fields[symbol]] = $"{symbol}: введите число в миллиметрах.";
            return double.NaN;
        }

        /// <summary>Формирует подсказку для зависимого диапазона размеров.</summary>
        /// <param name="min">Нижняя граница в миллиметрах.</param>
        /// <param name="max">Верхняя граница в миллиметрах.</param>
        /// <param name="length">
        /// Длина корпуса для вычисления погрешности ширины секции.
        /// Для диапазона длины масштаб задают сами границы.
        /// </param>
        /// <returns>
        /// Границы диапазона или сообщение, что при таком сочетании размеров диапазон пуст.
        /// </returns>
        private static string FormatRange(double min, double max, double? length = null)
        {
            // Как и в Validate(), учитываем погрешность нескольких операций с длиной корпуса.
            double scale = length ?? Math.Max(min, max);
            double tolerance = 4 * (Math.BitIncrement(scale) - scale);
            if (min > max + tolerance)
            {
                return "При этих параметрах допустимых значений нет.";
            }

            if (Math.Abs(max - min) <= tolerance)
            {
                return $"Допустимо: {FormatLimit(min)} мм";
            }

            return $"Допустимо: {FormatLimit(min)}–{FormatLimit(max)} мм";
        }

        /// <summary>Форматирует границу диапазона с точностью до трёх десятичных знаков.</summary>
        /// <param name="value">Расчётное значение в миллиметрах.</param>
        /// <returns>Строка со знаком приближения, если значение пришлось округлить.</returns>
        private static string FormatLimit(double value)
        {
            string formatted = value.ToString("0.###", _russian);
            return Math.Round(value, 3) == value ? formatted : $"≈{formatted}";
        }

        /// <summary>Проверяет готовность формы к запуску построителя.</summary>
        /// <returns>
        /// true, если все параметры введены, проверка пройдена и построитель свободен.
        /// </returns>
        private bool CanBuild() => _parameters != null && !HasErrors && !IsBusy;

        /// <summary>
        /// Повторно проверяет ввод, запускает построитель и сообщает о результате в строке
        /// состояния.
        /// </summary>
        private async void BuildModel()
        {
            UpdateValidation();
            var parameters = _parameters;
            if (parameters == null || !CanBuild())
            {
                return;
            }

            SetBusy(true);
            try
            {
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

        /// <summary>Обновляет состояние занятости и доступность команд формы.</summary>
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
        /// Имя свойства или индексатора, значение которого следует перечитать.
        /// </param>
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
