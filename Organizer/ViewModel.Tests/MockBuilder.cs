namespace ViewModel.Tests
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    using Core;

    /// <summary>
    /// Запоминает запросы формы и имитирует завершение построения.
    /// </summary>
    internal sealed class MockBuilder : IOrganizerBuilder
    {
        /// <summary>Параметры всех запросов к построителю.</summary>
        internal List<OrganizerParameters> Calls { get; } =
            new List<OrganizerParameters>();

        /// <summary>Ответ, которым тест управляет ходом построения.</summary>
        internal Task Result { get; set; } = Task.CompletedTask;

        /// <inheritdoc/>
        public Task BuildAsync(OrganizerParameters parameters)
        {
            Calls.Add(parameters);
            return Result;
        }
    }
}
