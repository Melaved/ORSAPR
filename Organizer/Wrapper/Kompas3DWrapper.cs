namespace Wrapper
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;

    using Kompas6API5;

    /// <summary>
    /// Операции Automation API 5 с новой, принадлежащей данному построению
    /// деталью.
    /// </summary>
    internal sealed class Kompas3DWrapper
    {
        /// <summary>Плоскость основания o3d_planeXOY в API 5.</summary>
        private const short PlaneXoy = 1;

        /// <summary>Тип объекта «Эскиз».</summary>
        private const short Sketch = 5;

        /// <summary>Выдавливание основания нового тела.</summary>
        private const short BaseExtrusion = 24;

        /// <summary>Приклеивание выдавливанием к готовому телу.</summary>
        private const short BossExtrusion = 25;

        /// <summary>Код главного компонента pTop_Part.</summary>
        private const int TopPart = -1;

        /// <summary>Прямое выдавливание от плоскости XOY.</summary>
        private const short NormalDirection = 0;

        /// <summary>Выдавливание на заданное расстояние.</summary>
        private const short Blind = 0;

        /// <summary>Основная линия замкнутого контура эскиза.</summary>
        private const int MainLineStyle = 1;

        /// <summary>MK_E_UNAVAILABLE при отсутствии активной САПР.</summary>
        private const int ObjectUnavailable = unchecked((int)0x800401E3);

        /// <summary>Приложение, к которому подключён построитель.</summary>
        private KompasObject? _application;

        /// <summary>Только создаваемая сейчас деталь.</summary>
        private ksDocument3D? _document;

        /// <summary>Основной компонент детали.</summary>
        private ksPart? _part;

        /// <summary>Эскиз текущей операции выдавливания.</summary>
        private ksEntity? _sketch;

        /// <summary>Эскиз, для которого ещё нужен вызов EndEdit.</summary>
        private ksSketchDefinition? _editing;

        /// <summary>Плоский редактор текущего эскиза.</summary>
        private ksDocument2D? _drawing;

        /// <summary>
        /// Текущий этап построения, который попадёт в сообщение при ошибке.
        /// </summary>
        internal string Stage { get; private set; } =
            "Подключение к КОМПАС-3D";

        /// <summary>
        /// Подключается к запущенному КОМПАС-3D или запускает его через COM.
        /// </summary>
        internal void Connect()
        {
            Stage = "Подключение к КОМПАС-3D";
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException(
                    "API КОМПАС-3D требует Windows.");
            }

            var type = Type.GetTypeFromProgID("KOMPAS.Application.5")
                ?? throw new InvalidOperationException(
                    "Сервер KOMPAS.Application.5 не зарегистрирован.");
            Guid classId = type.GUID;
            int result = GetActiveObject(
                ref classId,
                IntPtr.Zero,
                out object? instance);
            if (result == ObjectUnavailable)
            {
                instance = Activator.CreateInstance(type);
            }
            else
            {
                Marshal.ThrowExceptionForHR(result);
            }

            _application =
                Require<KompasObject>(instance, "интерфейс приложения API 5");
            _application.Visible = true;
            _application.ActivateControllerAPI();
        }

        /// <summary>
        /// Создаёт видимый документ детали и выбирает в нём основной
        /// компонент.
        /// </summary>
        internal void CreatePart()
        {
            Stage = "Создание нового документа детали";
            var document = Require<ksDocument3D>(
                _application!.Document3D(),
                "новый документ 3D");
            Check(document.Create(false, true), "создание видимой детали");

            // С этого момента при ошибке можно закрыть только этот документ.
            _document = document;
            _part = Require<ksPart>(
                document.GetPart(TopPart),
                "главный компонент детали");
        }

        /// <summary>
        /// Создаёт эскиз на плоскости XOY и начинает его редактирование.
        /// </summary>
        /// <param name="name">
        /// Название элемента, используемое в сообщении о текущем этапе.
        /// </param>
        internal void CreateSketch(string name)
        {
            Stage = $"{name} — эскиз";
            var plane = Require<ksEntity>(
                _part!.GetDefaultEntity(PlaneXoy),
                "плоскость XOY");
            _sketch = Require<ksEntity>(_part.NewEntity(Sketch), "эскиз");
            var definition = Require<ksSketchDefinition>(
                _sketch.GetDefinition(),
                "параметры эскиза");
            Check(definition.SetPlane(plane), "назначение плоскости");
            Check(_sketch.Create(), "создание эскиза");
            object drawing = definition.BeginEdit();
            _editing = definition;
            _drawing = Require<ksDocument2D>(drawing, "редактор эскиза");
        }

        /// <summary>
        /// Строит в открытом эскизе замкнутый прямоугольник из четырёх
        /// отрезков.
        /// </summary>
        /// <param name="x">Координата начального угла по оси X, мм.</param>
        /// <param name="y">Координата начального угла по оси Y, мм.</param>
        /// <param name="dx">Размер контура вдоль оси X, мм.</param>
        /// <param name="dy">Размер контура вдоль оси Y, мм.</param>
        internal void AddRectangle(double x, double y, double dx, double dy)
        {
            double right = x + dx;
            double back = y + dy;

            AddLine(x, y, right, y);
            AddLine(right, y, right, back);
            AddLine(right, back, x, back);
            AddLine(x, back, x, y);
        }

        /// <summary>
        /// Завершает эскиз и выдавливает его контур на заданное расстояние.
        /// </summary>
        /// <param name="depth">Глубина выдавливания, мм.</param>
        /// <param name="isBase">
        /// true для создания основания, false для приклеивания к готовому
        /// телу.
        /// </param>
        /// <param name="name">Название операции в дереве детали.</param>
        internal void Extrude(double depth, bool isBase, string name)
        {
            Check(_editing!.EndEdit(), "завершение эскиза");
            _editing = null;
            _drawing = null;
            Stage = $"{name} — выдавливание";
            var feature = Require<ksEntity>(
                _part!.NewEntity(isBase ? BaseExtrusion : BossExtrusion),
                "операция выдавливания");
            feature.name = name;
            if (isBase)
            {
                var definition = Require<ksBaseExtrusionDefinition>(
                    feature.GetDefinition(),
                    "параметры основания");
                Check(
                    definition.SetSketch(_sketch),
                    "назначение эскиза основания");
                definition.directionType = NormalDirection;
                Check(
                    definition.SetSideParam(true, Blind, depth, 0, false),
                    "глубина основания");
            }
            else
            {
                var definition = Require<ksBossExtrusionDefinition>(
                    feature.GetDefinition(),
                    "параметры приклеивания");
                Check(
                    definition.SetSketch(_sketch),
                    "назначение эскиза стенки");
                definition.directionType = NormalDirection;
                Check(
                    definition.SetSideParam(true, Blind, depth, 0, false),
                    "высота стенки");
            }

            Check(feature.Create(), "создание операции");
            _sketch = null;
        }

        /// <summary>
        /// Перестраивает основной компонент после создания стенок и
        /// перегородок.
        /// </summary>
        internal void Rebuild()
        {
            Stage = "Завершение построения";
            Check(_part!.RebuildModel(), "перестроение готовой детали");
        }

        /// <summary>Закрывает созданную для замера деталь.</summary>
        internal void ClosePart()
        {
            Stage = "Закрытие тестовой детали";
            Check(_document!.close(), "закрытие тестовой детали");
            _document = null;
        }

        /// <summary>
        /// При сбое пытается завершить редактирование эскиза и закрыть
        /// созданную деталь.
        /// </summary>
        /// <returns>
        /// Пояснение об ошибках закрытия или пустая строка при успешной
        /// очистке.
        /// </returns>
        internal string Abort()
        {
            var issues = new List<string>();
            if (_editing != null)
            {
                try
                {
                    if (!_editing.EndEdit())
                    {
                        issues.Add(
                            "Не удалось выйти из редактирования эскиза.");
                    }
                }
                catch (Exception ex)
                {
                    issues.Add($"Выход из эскиза: {ex.Message}");
                }
            }

            if (_document != null)
            {
                try
                {
                    if (!_document.close())
                    {
                        issues.Add(
                            "Не удалось закрыть незавершённую деталь.");
                    }
                }
                catch (Exception ex)
                {
                    issues.Add(
                        $"Закрытие незавершённой детали: {ex.Message}");
                }
            }

            return issues.Count == 0
                ? string.Empty : $" {string.Join(" ", issues)}";
        }

        /// <summary>
        /// Очищает сохранённые ссылки на объекты КОМПАС-3D. Готовая деталь
        /// остаётся открытой.
        /// </summary>
        internal void Detach()
        {
            _drawing = null;
            _editing = null;
            _sketch = null;
            _part = null;
            _document = null;
            _application = null;
        }

        /// <summary>
        /// Запрашивает в Windows уже запущенный COM-объект по идентификатору
        /// класса.
        /// </summary>
        /// <param name="classId">Идентификатор COM-класса приложения.</param>
        /// <param name="reserved">
        /// Зарезервированный указатель, передаётся нулевым.
        /// </param>
        /// <param name="instance">Найденный экземпляр приложения.</param>
        /// <returns>Код результата HRESULT.</returns>
        [DllImport("oleaut32.dll", ExactSpelling = true)]
        private static extern int GetActiveObject(
            ref Guid classId,
            IntPtr reserved,
            [MarshalAs(UnmanagedType.IUnknown)] out object? instance);

        /// <summary>
        /// Проверяет тип объекта, полученного от API КОМПАС-3D.
        /// </summary>
        /// <typeparam name="T">Ожидаемый тип интерфейса API.</typeparam>
        /// <param name="value">Объект, возвращённый API.</param>
        /// <param name="what">
        /// Описание объекта для сообщения об ошибке.
        /// </param>
        /// <returns>Объект требуемого типа.</returns>
        /// <exception cref="InvalidOperationException">
        /// Объект отсутствует или имеет другой тип.
        /// </exception>
        private static T Require<T>(object? value, string what)
            where T : class
        {
            return value as T
                ?? throw new InvalidOperationException(
                    $"КОМПАС не предоставил объект: {what}.");
        }

        /// <summary>Проверяет результат операции КОМПАС-3D.</summary>
        /// <param name="success">Признак успешного завершения вызова.</param>
        /// <param name="operation">
        /// Название операции для сообщения об ошибке.
        /// </param>
        /// <exception cref="InvalidOperationException">
        /// КОМПАС-3D отклонил операцию.
        /// </exception>
        private static void Check(bool success, string operation)
        {
            if (!success)
            {
                throw new InvalidOperationException(
                    $"КОМПАС отклонил операцию: {operation}.");
            }
        }

        /// <summary>
        /// Проводит отрезок основной линией в открытом эскизе.
        /// </summary>
        /// <param name="x1">Координата X начала, мм.</param>
        /// <param name="y1">Координата Y начала, мм.</param>
        /// <param name="x2">Координата X конца, мм.</param>
        /// <param name="y2">Координата Y конца, мм.</param>
        private void AddLine(double x1, double y1, double x2, double y2)
        {
            var line = _drawing!.ksLineSeg(x1, y1, x2, y2, MainLineStyle);
            Check(line != 0, "отрезок эскиза");
        }
    }
}
