namespace StressTesting
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// Используемые поля структуры Windows MEMORYSTATUSEX. Размер и смещения
    /// в байтах соответствуют объявлению структуры в заголовке sysinfoapi.h.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    internal struct MemoryStatus
    {
        /// <summary>Размер всей структуры в байтах.</summary>
        [FieldOffset(0)]
        internal uint Length;

        /// <summary>Установленная физическая память в байтах.</summary>
        [FieldOffset(8)]
        internal ulong Total;

        /// <summary>Доступная физическая память в байтах.</summary>
        [FieldOffset(16)]
        internal ulong Available;
    }
}
