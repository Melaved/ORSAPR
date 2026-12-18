namespace Wrapper
{
    using System;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Core;

    /// <summary>
    /// Создаёт отдельную деталь органайзера по числовым параметрам формы.
    /// </summary>
    public sealed class OrganizerBuilder : IOrganizerBuilder
    {
        /// <summary>Сеанс КОМПАС-3D для текущего построения.</summary>
        private readonly Kompas3DWrapper _kompas = new Kompas3DWrapper();

        /// <summary>
        /// Строит модель в отдельном STA-потоке для работы с COM API
        /// КОМПАС-3D.
        /// </summary>
        /// <param name="parameters">Числовые параметры органайзера.</param>
        /// <returns>
        /// Задача, по которой можно дождаться построения или получить его
        /// ошибку.
        /// </returns>
        /// <exception cref="PlatformNotSupportedException">
        /// Приложение запущено за пределами Windows.
        /// </exception>
        public Task BuildAsync(OrganizerParameters parameters)
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException(
                    "Для построения нужна Windows с КОМПАС-3D v25.");
            }

            var completion = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    Build(parameters);
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            });
            thread.Name = "Построение в КОМПАС-3D";
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return completion.Task;
        }

        /// <summary>
        /// Проверяет размеры и создаёт деталь с основанием, четырьмя стенками
        /// и перегородками выбранной конфигурации.
        /// </summary>
        /// <param name="parameters">Числовые параметры органайзера.</param>
        /// <exception cref="ArgumentNullException">
        /// Набор параметров не передан.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Нарушены ограничения размеров или размещения секций.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Сбой при работе с КОМПАС-3D. В сообщении указан этап построения.
        /// </exception>
        public void Build(OrganizerParameters parameters)
        {
            BuildPart(parameters, closeAfterBuild: false);
        }

        /// <summary>
        /// Строит и закрывает только созданную для замера деталь.
        /// </summary>
        /// <param name="parameters">Контрольные размеры.</param>
        /// <returns>Длительность построения без закрытия документа.</returns>
        public TimeSpan MeasureBuild(OrganizerParameters parameters)
        {
            return BuildPart(parameters, closeAfterBuild: true);
        }

        /// <summary>Выполняет операции в одном сеансе API 5.</summary>
        /// <param name="parameters">Размеры органайзера.</param>
        /// <param name="closeAfterBuild">Закрыть тестовую деталь.</param>
        /// <returns>Время от подключения до перестроения модели.</returns>
        private TimeSpan BuildPart(
            OrganizerParameters parameters,
            bool closeAfterBuild)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            var errors = parameters.Validate();
            if (errors.Count != 0)
            {
                throw new ArgumentException(
                    string.Join(" ", errors.Values.Distinct()),
                    nameof(parameters));
            }

            lock (_kompas)
            {
                try
                {
                    long start = Stopwatch.GetTimestamp();
                    _kompas.Connect();
                    _kompas.CreatePart();
                    BuildBase(parameters);
                    BuildOuterWalls(parameters);
                    BuildPartitions(parameters);
                    _kompas.Rebuild();
                    TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

                    if (closeAfterBuild)
                    {
                        _kompas.ClosePart();
                    }

                    return elapsed;
                }
                catch (Exception exception)
                {
                    string stage = _kompas.Stage;
                    string cleanup = _kompas.Abort();
                    throw new InvalidOperationException(
                        $"{stage}. {exception.Message}{cleanup}",
                        exception);
                }
                finally
                {
                    _kompas.Detach();
                }
            }
        }

        /// <summary>
        /// Создаёт основание на весь наружный контур длиной L и шириной W.
        /// </summary>
        /// <param name="parameters">Габариты и толщина дна.</param>
        private void BuildBase(OrganizerParameters parameters)
        {
            AddFeature(
                "Основание",
                0,
                0,
                parameters.Length,
                parameters.Width,
                parameters.Thickness,
                true);
        }

        /// <summary>
        /// Размещает две торцевые и две продольные стенки по контуру
        /// основания.
        /// </summary>
        /// <param name="parameters">
        /// Размеры корпуса, его наружная высота и толщина стенок.
        /// </param>
        private void BuildOuterWalls(OrganizerParameters parameters)
        {
            decimal thickness = parameters.Thickness;
            decimal betweenEnds = parameters.Length - (2 * thickness);

            AddFeature(
                "Левая торцевая стенка",
                0,
                0,
                thickness,
                parameters.Width,
                parameters.Height,
                false);
            AddFeature(
                "Правая торцевая стенка",
                parameters.Length - thickness,
                0,
                thickness,
                parameters.Width,
                parameters.Height,
                false);
            AddFeature(
                "Передняя продольная стенка",
                thickness,
                0,
                betweenEnds,
                thickness,
                parameters.Height,
                false);
            AddFeature(
                "Задняя продольная стенка",
                thickness,
                parameters.Width - thickness,
                betweenEnds,
                thickness,
                parameters.Height,
                false);
        }

        /// <summary>
        /// Размещает границы равных секций и, по выбору пользователя,
        /// поперечную перегородку.
        /// </summary>
        /// <param name="parameters">Размеры и число секций.</param>
        private void BuildPartitions(OrganizerParameters parameters)
        {
            decimal thickness = parameters.Thickness;

            for (int i = 1; i < parameters.SectionCount; i++)
            {
                decimal x = parameters.GetSectionStart(i + 1) - thickness;
                AddFeature(
                    $"Перегородка {i}",
                    x,
                    thickness,
                    thickness,
                    parameters.Width - (2 * thickness),
                    parameters.Height,
                    false);
            }

            if (parameters.GetDividerBounds() is { } divider)
            {
                int? section = parameters.DividedSection;
                AddFeature(
                    $"Поперечная перегородка секции {section}",
                    divider.X,
                    divider.Y,
                    divider.Length,
                    divider.Width,
                    parameters.Height,
                    false);
            }
        }

        /// <summary>
        /// Создаёт прямоугольный эскиз на плоскости XOY и выдавливает его.
        /// </summary>
        /// <param name="name">Имя операции в дереве детали.</param>
        /// <param name="x">Координата начального угла по оси X, мм.</param>
        /// <param name="y">Координата начального угла по оси Y, мм.</param>
        /// <param name="dx">Размер контура вдоль оси X, мм.</param>
        /// <param name="dy">Размер контура вдоль оси Y, мм.</param>
        /// <param name="height">Расстояние выдавливания, мм.</param>
        /// <param name="isBase">
        /// true для основания, false для приклеивания стенки или перегородки.
        /// </param>
        private void AddFeature(
            string name,
            decimal x,
            decimal y,
            decimal dx,
            decimal dy,
            decimal height,
            bool isBase)
        {
            // Все эскизы лежат на XOY. Стенки приклеиваются с перекрытием
            // толщины дна.
            _kompas.CreateSketch(name);
            _kompas.AddRectangle(
                (double)x,
                (double)y,
                (double)dx,
                (double)dy);
            _kompas.Extrude((double)height, isBase, name);
        }
    }
}
