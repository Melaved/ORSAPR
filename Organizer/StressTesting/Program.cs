namespace StressTesting
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Text;

    using Core;
    using Wrapper;

    /// <summary>Серия построений со средними размерами.</summary>
    internal static class Program
    {
        /// <summary>Масштаб для усечения результатов до тысячных.</summary>
        private const decimal DisplayScale = 1000m;

        /// <summary>Завершить цикл после текущей детали.</summary>
        private static volatile bool _stopRequested;

        /// <summary>Запускает замеры на одном STA-потоке.</summary>
        /// <param name="args">Необязательное число построений.</param>
        /// <returns>Нулевой код при штатном завершении.</returns>
        [STAThread]
        private static int Main(string[] args)
        {
            int limit = 0;
            if (args.Length > 1
                || (args.Length == 1
                    && (!int.TryParse(args[0], out limit) || limit <= 0)))
            {
                Console.Error.WriteLine("Задайте число моделей больше 0.");
                return 2;
            }

            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                _stopRequested = true;
            };

            try
            {
                Run(limit);
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Ошибка замера. {exception.Message}");
                return 1;
            }
        }

        /// <summary>Выполняет серию до сбоя, лимита или Ctrl+C.</summary>
        /// <param name="limit">Ноль означает серию без лимита.</param>
        private static void Run(int limit)
        {
            var builder = new OrganizerBuilder();
            var parameters = new OrganizerParameters
            {
                Length = 350,
                Width = 175,
                Height = 100,
                Thickness = 6.5m,
                SectionCount = 4,
                DividedSection = 2,
                DividerOffset = 77.75m,
            };

            var directory = Directory.CreateDirectory("TestResults");
            string fileName =
                $"stress-{DateTime.Now:yyyyMMdd-HHmmss-fff}.csv";
            string path = Path.Combine(directory.FullName, fileName);
            using var file = new FileStream(
                path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var log = new StreamWriter(file, Encoding.UTF8);
            string statusPath = Path.ChangeExtension(path, ".log");
            using var status = new StreamWriter(
                statusPath, false, Encoding.UTF8);
            status.AutoFlush = true;
            status.WriteLine($"Начало {DateTimeOffset.Now:O}");
            status.WriteLine($"Данные {fileName}");
            status.WriteLine(limit == 0 ? "Без лимита" : $"Лимит {limit}");
            status.WriteLine(
                $"Корпус {parameters.Length} × {parameters.Width} × " +
                $"{parameters.Height} мм, толщина {parameters.Thickness} мм");
            status.WriteLine(
                $"Секций {parameters.SectionCount}, перегородка в секции " +
                $"{parameters.DividedSection}, " +
                $"отступ {parameters.DividerOffset} мм");
            log.AutoFlush = true;
            log.WriteLine("Модель;Время (мс);ОЗУ (ГиБ);Загрузка ЦП (%)");
            Console.WriteLine($"Файл измерений — {path}");
            Console.WriteLine($"Журнал — {statusPath}");
            Console.WriteLine("Для остановки нажмите Ctrl+C.");

            long count = 0;
            try
            {
                while (!_stopRequested && (limit == 0 || count < limit))
                {
                    var (time, memory, cpu) = Measure(builder, parameters);
                    log.WriteLine($"{count + 1};{time};{memory};{cpu}");
                    count++;
                    Console.WriteLine($"Модель {count} за {time} мс");
                }
            }
            catch (Exception exception)
            {
                status.WriteLine($"Сбой {DateTimeOffset.Now:O}");
                status.WriteLine($"Завершено замеров {count}");
                status.WriteLine(exception);
                throw;
            }

            string reason = _stopRequested ? "Ctrl+C" : "достигнут лимит";
            status.WriteLine($"Остановка {DateTimeOffset.Now:O} — {reason}");
            status.WriteLine($"Завершено замеров {count}");
        }

        /// <summary>Собирает показатели для одной детали.</summary>
        /// <param name="builder">Построитель с закрытием детали.</param>
        /// <param name="parameters">Одинаковый набор для всей серии.</param>
        /// <returns>Время, занятая память и загрузка ЦП для CSV.</returns>
        private static (string Time, string Memory, string Cpu) Measure(
            OrganizerBuilder builder,
            OrganizerParameters parameters)
        {
            var start = SystemMetrics.ReadCpuTimes();
            TimeSpan duration = builder.MeasureBuild(parameters);
            var end = SystemMetrics.ReadCpuTimes();
            decimal? load = SystemMetrics.CalculateCpuLoad(start, end);
            decimal memory = SystemMetrics.ReadUsedMemory();
            decimal elapsed =
                (decimal)duration.Ticks / TimeSpan.TicksPerMillisecond;
            string cpu = load is decimal value ? Format(value) : string.Empty;
            return (Format(elapsed), Format(memory), cpu);
        }

        /// <summary>Отбрасывает знаки после тысячных.</summary>
        /// <param name="value">Результат измерения.</param>
        /// <returns>Десятичное число для CSV.</returns>
        private static string Format(decimal value)
        {
            decimal truncated =
                decimal.Truncate(value * DisplayScale) / DisplayScale;
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            return string.Create(culture, $"{truncated}");
        }
    }
}
