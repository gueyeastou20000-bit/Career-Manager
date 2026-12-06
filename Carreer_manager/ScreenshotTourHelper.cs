using System.Runtime.InteropServices.WindowsRuntime;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Pages;
using Carreer_manager.Services.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Carreer_manager;

internal static class ScreenshotTourHelper
{
    public static async Task RunIfRequestedAsync(MainWindow window, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1440, 920));
        await Task.Delay(700);

        var auth = App.Services.GetRequiredService<IAuthService>();
        var nav = App.Services.GetRequiredService<INavigationService>();

        // 1. Écran de connexion
        await CaptureAsync(window.Content, Path.Combine(outputDir, "01_login.png"));

        // 2. Erreur de connexion (compte en attente / identifiants invalides)
        window.PrepareLoginForCapture("pending@careermanager.local", "Demo@1234");
        await window.TriggerLoginForCaptureAsync();
        await Task.Delay(350);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "02_login_error_pending.png"));

        // 3. Création de compte (champs valides)
        window.SwitchToAuthTab(true);
        await Task.Delay(350);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "03_register.png"));

        // 4. Création de compte (erreurs de validation : mot de passe faible / champs invalides)
        window.PrepareRegisterForCapture("A", "email-invalide", "123", "456");
        await window.TriggerRegisterForCaptureAsync();
        await Task.Delay(350);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "04_register_validation_error.png"));

        // 5. Connexion Admin réelle -> Accueil / Dashboard
        await auth.LoginAsync("admin@careermanager.local", "Admin@1234");
        await Task.Delay(700);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "05_home_dashboard.png"));

        // 6. Profil utilisateur
        nav.NavigateTo("Profile");
        await Task.Delay(700);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "06_profile.png"));

        // 7. Gestion des sessions
        nav.NavigateTo("Sessions");
        await Task.Delay(700);
        await CaptureAsync(window.Content, Path.Combine(outputDir, "07_sessions.png"));

        // 8. Consultation des clubs + formulaire
        nav.NavigateTo("Clubs");
        await Task.Delay(700);
        if (window.CurrentFrameContent is ClubsPage clubsPage)
        {
            clubsPage.SelectFirstClubForCapture();
            await Task.Delay(400);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "08_clubs.png"));

            // 9. Liste vide & recherche sans résultat
            clubsPage.SetSearchFilterForCapture("ZZZ_CLUB_INEXISTANT");
            await Task.Delay(500);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "09_clubs_empty_state.png"));

            // 10. État de chargement visible
            clubsPage.SetLoadingPreviewForCapture(true);
            await Task.Delay(250);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "10_loading_state.png"));
            clubsPage.SetLoadingPreviewForCapture(false);
        }

        // 11. Consultation des ligues & compétitions + formulaire
        nav.NavigateTo("Competitions");
        await Task.Delay(700);
        if (window.CurrentFrameContent is CompetitionsPage compPage)
        {
            compPage.SelectFirstCompetitionForCapture();
            await Task.Delay(450);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "11_competitions.png"));

            compPage.SwitchToLeaguesTabForCapture();
            await Task.Delay(450);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "12_leagues.png"));
        }

        // 12. Administration des comptes & rôles
        nav.NavigateTo("UsersRoles");
        await Task.Delay(700);
        if (window.CurrentFrameContent is UsersAdminPage usersPage)
        {
            usersPage.SelectFirstUserForCapture();
            await Task.Delay(450);
            await CaptureAsync(window.Content, Path.Combine(outputDir, "13_users_admin.png"));
        }

        window.Close();
    }

    private static async Task CaptureAsync(UIElement element, string filePath)
    {
        var rtb = new RenderTargetBitmap();
        await rtb.RenderAsync(element);
        var pixelBuffer = await rtb.GetPixelsAsync();
        byte[] pixels = pixelBuffer.ToArray();

        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            (uint)rtb.PixelWidth,
            (uint)rtb.PixelHeight,
            96,
            96,
            pixels);
        await encoder.FlushAsync();

        stream.Seek(0);
        using var fileStream = File.Create(filePath);
        await stream.AsStreamForRead().CopyToAsync(fileStream);
    }
}
