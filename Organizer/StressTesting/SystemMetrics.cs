namespace StressTesting
{
    using System;
    using System.ComponentModel;
    using System.Runtime.InteropServices;

    /// <summary>Общесистемные счётчики Windows.</summary>
    internal static class SystemMetrics
    {
        /// <summary>Число байтов в одном двоичном гигабайте.</summary>
        private const decimal BytesPerGigabyte = 1024m * 1024 * 1024;

        /// <summary>Измеряет суммарное время по процессорам.</summary>
        /// <returns>Простой и общее время в единицах FILETIME.</returns>
        internal static (long Idle, long Total) ReadCpuTimes()
        {
            if (!GetSystemTimes(
                out long idle,
                out long kernel,
                out long user))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            // В Windows время ядра уже включает простой.
            return (idle, kernel + user);
        }

        /// <summary>Вычисляет загрузку между замерами.</summary>
        /// <param name="start">Показания перед построением.</param>
        /// <param name="end">Показания после построения.</param>
        /// <returns>Загрузка в процентах или null без данных.</returns>
        internal static decimal? CalculateCpuLoad(
            (long Idle, long Total) start,
            (long Idle, long Total) end)
        {
            long total = end.Total - start.Total;
            long idle = end.Idle - start.Idle;
            return total > 0 ? 100m * (total - idle) / total : null;
        }

        /// <summary>Читает объём занятой физической памяти всей ОС.</summary>
        /// <returns>Занятая память в ГБ.</returns>
        internal static decimal ReadUsedMemory()
        {
            var status = new MemoryStatus
            {
                Length = (uint)Marshal.SizeOf<MemoryStatus>(),
            };

            if (!GlobalMemoryStatusEx(ref status))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return (status.Total - status.Available) / BytesPerGigabyte;
        }

        /// <summary>Считывает три 64-разрядных значения FILETIME.</summary>
        /// <param name="idle">Суммарное время простоя.</param>
        /// <param name="kernel">Время ядра, включая простой.</param>
        /// <param name="user">Время в пользовательском режиме.</param>
        /// <returns>Успешность чтения системных счётчиков.</returns>
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(
            out long idle,
            out long kernel,
            out long user);

        /// <summary>Заполняет структуру MEMORYSTATUSEX.</summary>
        /// <param name="status">Буфер с заданным размером структуры.</param>
        /// <returns>Успешность чтения сведений о памяти.</returns>
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(
            ref MemoryStatus status);
    }
}
