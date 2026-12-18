using System.Windows;
using Gdrc.Desktop.ViewModels;

namespace Gdrc.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();

    }
}