using System.IO;
using System.Windows;
using Microsoft.Win32;
using SpellToPlay.Services;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Views;

/// <summary>Parent-only options, shown after the PIN has been entered. Dialogs and confirmations live here.</summary>
public partial class ParentWindow : Window
{
    public ParentWindow()
    {
        InitializeComponent();
    }

    private SettingsViewModel ViewModel => (SettingsViewModel)DataContext;

    private void OnAddTime(object sender, RoutedEventArgs e)
    {
        ViewModel.Main.AddRewardTime();
        Close();
    }

    private void OnTriggerNow(object sender, RoutedEventArgs e)
    {
        Close();
        ViewModel.Main.TriggerChallengeNow();
    }

    private void OnChangePin(object sender, RoutedEventArgs e)
    {
        if (PinWindow.CreatePin(this, isChange: true) is not { } created)
        {
            return;
        }

        try
        {
            ViewModel.Main.ChangePin(ViewModel.ParentPin, created.Secret);
            ViewModel.ParentPin = created.Pin;
            MessageBox.Show(this, "The parent PIN has been changed.", "Parent PIN", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The PIN could not be saved, so the old PIN still works.\n\n{ex.Message}",
                "Parent PIN", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnExit(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, ViewModel.Main.ExitQuestion,
            "Exit Spell to Play", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            ViewModel.Main.PauseWatchdog(ViewModel.ParentPin);
        }
        catch (IOException ex)
        {
            var anyway = MessageBox.Show(this,
                $"The watchdog could not be paused, so Spell to Play will start again in a few seconds.\n\n{ex.Message}\n\nExit anyway?",
                "Exit Spell to Play", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (anyway != MessageBoxResult.Yes)
            {
                return;
            }
        }

        ((App)Application.Current).ExitCleanly();
    }

    private void OnChooseImage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a picture",
            Filter = "Pictures|" + string.Join(";", ImageLoader.SupportedExtensions.Select(x => "*" + x)),
        };

        if (dialog.ShowDialog(this) == true)
        {
            ViewModel.SetPendingImage(dialog.FileName);
        }
    }

    private void OnDeleteWord(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            $"Delete \"{ViewModel.EditWord}\" from the word list? Its progress will be removed too.",
            "Delete word", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            ViewModel.DeleteSelectedWord();
        }
    }

    private void OnResetProgress(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this,
            "Reset all spelling progress? Every word will be treated as new again. The word list is not changed.",
            "Reset progress", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer == MessageBoxResult.Yes)
        {
            ViewModel.ResetProgress();
        }
    }
}
