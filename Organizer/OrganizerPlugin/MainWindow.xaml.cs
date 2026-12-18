namespace OrganizerPlugin
{
    using System.Windows;

    using ViewModel;
    using Wrapper;

    /// <summary>
    /// Главное окно ввода размеров и построения органайзера.
    /// </summary>
    public partial class MainWindow : Window
    {
        /// <summary>
        /// Загружает разметку окна и привязки к модели представления.
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel(new OrganizerBuilder());
        }
    }
}
