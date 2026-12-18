namespace ViewModel
{
    using System;
    using System.Windows.Input;

    /// <summary>
    /// Связывает кнопку формы с действием и условием его доступности.
    /// </summary>
    internal sealed class FormCommand : ICommand
    {
        /// <summary>Действие, связанное с кнопкой.</summary>
        private readonly Action _execute;

        /// <summary>Условие доступности действия.</summary>
        private readonly Func<bool> _canExecute;

        /// <summary>Создаёт команду для кнопки формы.</summary>
        /// <param name="execute">Действие по нажатию кнопки.</param>
        /// <param name="canExecute">Проверка доступности действия.</param>
        internal FormCommand(Action execute, Func<bool> canExecute)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        /// <summary>
        /// Возникает, когда привязанной кнопке нужно заново проверить
        /// доступность команды.
        /// </summary>
        public event EventHandler? CanExecuteChanged;

        /// <summary>
        /// Проверяет доступность действия по текущему состоянию формы.
        /// </summary>
        /// <param name="parameter">
        /// Параметр команды WPF. Кнопки органайзера его не используют.
        /// </param>
        /// <returns>true, если действие разрешено.</returns>
        public bool CanExecute(object? parameter) => _canExecute();

        /// <summary>Выполняет действие, если оно доступно.</summary>
        /// <param name="parameter">
        /// Параметр команды WPF. Кнопки органайзера его не используют.
        /// </param>
        public void Execute(object? parameter)
        {
            if (CanExecute(parameter))
            {
                _execute();
            }
        }

        /// <summary>
        /// Уведомляет кнопку об изменении условий выполнения команды.
        /// </summary>
        internal void Refresh() =>
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
