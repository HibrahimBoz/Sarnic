using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Portal.ArayuzTestleri.Altyapi;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class BaglamMenusuTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void ContextMenu_AltMenuluOgedePartPopupAcilir_IsCheckedOgedeCheckMarkGorunur()
    {
        oturum.StaCalistir(() =>
        {
            var dugme = new Button { Content = "Menü Hedefi", Width = 120, Height = 36 };
            var pencere = new Window
            {
                Title = "ContextMenu Testi",
                Width = 400,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = dugme
            };

            var altCocuk = new MenuItem { Header = "Alt Seçenek" };
            var altMenuOgesi = new MenuItem { Header = "Düzenle" };
            altMenuOgesi.Items.Add(altCocuk);

            var isaretliOge = new MenuItem
            {
                Header = "Etkin Seçenek",
                IsCheckable = true,
                IsChecked = true
            };
            var isaretsizOge = new MenuItem
            {
                Header = "Pasif Seçenek",
                IsCheckable = true,
                IsChecked = false
            };

            var menu = new ContextMenu { PlacementTarget = dugme };
            menu.Items.Add(altMenuOgesi);
            menu.Items.Add(isaretliOge);
            menu.Items.Add(isaretsizOge);
            dugme.ContextMenu = menu;

            try
            {
                pencere.Show();
                DispatcherPompa.Bekle(() => pencere.IsLoaded, hataIletisi: "Test penceresi yüklenemedi.");

                menu.IsOpen = true;
                DispatcherPompa.Bekle(
                    () => menu.IsLoaded && isaretliOge.IsLoaded && altMenuOgesi.IsLoaded,
                    hataIletisi: "ContextMenu öğeleri yüklenemedi.");

                isaretliOge.ApplyTemplate();
                isaretsizOge.ApplyTemplate();
                altMenuOgesi.ApplyTemplate();

                var acikCheckMark = isaretliOge.Template.FindName("CheckMark", isaretliOge) as UIElement;
                var gizliCheckMark = isaretsizOge.Template.FindName("CheckMark", isaretsizOge) as UIElement;
                Assert.NotNull(acikCheckMark);
                Assert.NotNull(gizliCheckMark);
                Assert.Equal(Visibility.Visible, acikCheckMark!.Visibility);
                Assert.Equal(Visibility.Collapsed, gizliCheckMark!.Visibility);

                altMenuOgesi.IsSubmenuOpen = true;
                DispatcherPompa.Bekle(
                    () => (altMenuOgesi.Template.FindName("PART_Popup", altMenuOgesi) as Popup)?.IsOpen == true,
                    hataIletisi: "Alt menülü öğenin PART_Popup bileşeni açılmadı.");

                var popup = altMenuOgesi.Template.FindName("PART_Popup", altMenuOgesi) as Popup;
                Assert.NotNull(popup);
                Assert.True(popup!.IsOpen);
                Assert.True(altCocuk.IsVisible);
            }
            finally
            {
                menu.IsOpen = false;
                pencere.Close();
            }
        });
    }
}
