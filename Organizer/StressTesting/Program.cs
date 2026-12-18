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

        /// <summary>Выполняет серию до лимита или Ctrl+C.</summary>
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
            using var file = new FileStream(path, FileMode.CreateNew);
            using var log = new StreamWriter(file, Encoding.UTF8);
            log.AutoFlush = true;
            log.WriteLine("Модель;Время (мс);ОЗУ (ГБ);Загрузка ЦП (%)");
            Console.WriteLine($"Файл измерений — {path}");
            Console.WriteLine("Для остановки нажмите Ctrl+C.");

            long count = 0;
            while (!_stopRequested && (limit == 0 || count < limit))
            {
                var start = SystemMetrics.ReadCpuTimes();
                TimeSpan duration = builder.MeasureBuild(parameters);
                var end = SystemMetrics.ReadCpuTimes();
                decimal? load = SystemMetrics.CalculateCpuLoad(start, end);
                decimal memory = SystemMetrics.ReadUsedMemory();
                decimal elapsed =
                    (decimal)duration.Ticks / TimeSpan.TicksPerMillisecond;
                string time = Format(elapsed);
                string cpu = load is decimal value
                    ? Format(value)
                    : string.Empty;

                count++;
                log.WriteLine($"{count};{time};{Format(memory)};{cpu}");
                Console.WriteLine($"Модель {count} за {time} мс");
            }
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
