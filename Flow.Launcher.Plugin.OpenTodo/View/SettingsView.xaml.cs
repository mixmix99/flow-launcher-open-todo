using System.Windows;
using System.Windows.Controls;
using Flow.Launcher.Plugin.OpenTodo.ViewModel;

namespace Flow.Launcher.Plugin.OpenTodo.View
{
    /// <summary>
    ///     The settings panel of the plugin.
    /// </summary>
    public partial class SettingsView : UserControl
    {
        #region Private Fields

        /// <summary>
        ///     The view model.
        /// </summary>
        private readonly SettingsViewModel _viewModel;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the panel.
        /// </summary>
        /// <param name="viewModel">The view model.</param>
        public SettingsView(SettingsViewModel viewModel)
        {
            _viewModel = viewModel;
            DataContext = viewModel;
            InitializeComponent();
        }

        #endregion

        #region Event handlers

        /// <summary>
        ///     Stores the token while it is typed (the password box cannot be bound).
        /// </summary>
        /// <param name="sender">The password box.</param>
        /// <param name="e">The event arguments.</param>
        private void OnApiTokenChanged(object sender, RoutedEventArgs e)
        {
            if (sender is PasswordBox box) _viewModel.Settings.ApiToken = box.Password;
        }

        /// <summary>
        ///     Fills the password box with the stored token.
        /// </summary>
        /// <param name="sender">The password box.</param>
        /// <param name="e">The event arguments.</param>
        private void OnApiTokenLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is PasswordBox box) box.Password = _viewModel.Settings.ApiToken ?? string.Empty;
        }

        /// <summary>
        ///     Saves when the panel loses focus, so changes survive a crash of Flow.
        /// </summary>
        /// <param name="sender">The panel.</param>
        /// <param name="e">The event arguments.</param>
        private void OnLostFocus(object sender, RoutedEventArgs e) => _viewModel.Persist();

        /// <summary>
        ///     Runs the connection test.
        /// </summary>
        /// <param name="sender">The button.</param>
        /// <param name="e">The event arguments.</param>
        private async void OnTestConnectionClick(object sender, RoutedEventArgs e) => await _viewModel.TestConnectionAsync();

        /// <summary>
        ///     Saves when the panel is closed.
        /// </summary>
        /// <param name="sender">The panel.</param>
        /// <param name="e">The event arguments.</param>
        private void OnUnloaded(object sender, RoutedEventArgs e) => _viewModel.Save();

        #endregion
    }
}
