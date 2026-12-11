using System.Windows.Markup;
using Forge.Core.Domain;

namespace Forge.Desktop.Infrastructure;

/// <summary>
/// XAML içinde iki dilli metin: {inf:T 'Türkçe', 'English'}.
/// Dil değiştiğinde ana pencere yeniden oluşturulduğu için metinler yeni dile göre yüklenir.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string tr, string en) : MarkupExtension
{
    public string Tr { get; } = tr;
    public string En { get; } = en;
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Tr, En);
}
