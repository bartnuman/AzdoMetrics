using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Markup.Xaml;
using AzdoQualityMetrics.ViewModels;
namespace AzdoQualityMetrics.Views;

public partial class MainWindow : Window
{
    public MainWindow() 
    { 
        InitializeComponent();

        var output = this.FindControl<TextBox>("LogOutput");
        
        if (output is not null) output.TextChanged += (_, _) => Dispatcher.UIThread.Post(() => 
        {
            output.CaretIndex = output.Text?.Length ?? 0; 
        });

        Opened += async (_, _) => 
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.Attach(this); 
                
                await vm.InitializeAsync();
            }
        };
    }
    
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
