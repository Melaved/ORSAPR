namespace Core
{
    using System.Threading.Tasks;

    /// <summary>
    /// Контракт построения детали по проверенным параметрам.
    /// </summary>
    public interface IOrganizerBuilder
    {
        /// <summary>
        /// Завершает задачу после построения или сообщает об ошибке.
        /// </summary>
        /// <param name="parameters">Размеры и выбранная перегородка.</param>
        /// <returns>Задача построения детали.</returns>
        Task BuildAsync(OrganizerParameters parameters);
    }
}
