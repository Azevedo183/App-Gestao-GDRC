using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Gdrc.Desktop.Views;

/// <summary>Moldura comum dos pop-ups. O conteúdo escrito dentro da tag vai para o corpo.</summary>
[ContentProperty(nameof(Corpo))]
public partial class ModalShell : UserControl
{
    public static readonly DependencyProperty TituloProperty =
        DependencyProperty.Register(nameof(Titulo), typeof(string), typeof(ModalShell), new PropertyMetadata(""));
    public static readonly DependencyProperty SubtituloProperty =
        DependencyProperty.Register(nameof(Subtitulo), typeof(string), typeof(ModalShell), new PropertyMetadata(""));
    public static readonly DependencyProperty CorProperty =
        DependencyProperty.Register(nameof(Cor), typeof(Brush), typeof(ModalShell),
            new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0x19, 0x76, 0xD2))));
    public static readonly DependencyProperty LarguraProperty =
        DependencyProperty.Register(nameof(Largura), typeof(double), typeof(ModalShell), new PropertyMetadata(640.0));
    public static readonly DependencyProperty CorpoProperty =
        DependencyProperty.Register(nameof(Corpo), typeof(object), typeof(ModalShell), new PropertyMetadata(null));
    public static readonly DependencyProperty RodapeProperty =
        DependencyProperty.Register(nameof(Rodape), typeof(object), typeof(ModalShell), new PropertyMetadata(null));

    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Subtitulo { get => (string)GetValue(SubtituloProperty); set => SetValue(SubtituloProperty, value); }
    public Brush Cor { get => (Brush)GetValue(CorProperty); set => SetValue(CorProperty, value); }
    public double Largura { get => (double)GetValue(LarguraProperty); set => SetValue(LarguraProperty, value); }
    public object? Corpo { get => GetValue(CorpoProperty); set => SetValue(CorpoProperty, value); }
    public object? Rodape { get => GetValue(RodapeProperty); set => SetValue(RodapeProperty, value); }

    public ModalShell()
    {
        InitializeComponent();
    }
}