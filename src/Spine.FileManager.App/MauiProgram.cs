using Microsoft.Maui.LifecycleEvents;
using Microsoft.Extensions.Logging;
using Plugin.Maui.Spine.Extensions;
using Spine.FileManager.Services;
using Spine.FileManager.Storage.FileSystem;

namespace Spine.FileManager;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseSpine(options =>
            {
                options.Windows.InitialWidth = 1200;
                options.Windows.InitialHeight = 760;
                options.Windows.MinWidth = 480;
                options.Windows.MinHeight = 360;
                // Mica or Acrylic behind the window, the user's choice in Settings: Spine's on Windows, WindowMaterial on the Mac.
                options.Windows.Backdrop = WindowBackdrops.ForWindows;
                // A tray icon with the shortcuts (ShortcutHandler). Closing the window keeps the app running in the
                // background, so other devices can still send files and transfers go on.
                options.Shortcuts.UseHandler<ShortcutHandler>();
                // The explorer draws its own tab row in the title bar and has no header bar: keep the plain title bar's
                // height (Spine's unified row, the default since 0.261209.1836, is 8 points taller).
                options.MacOS.UnifiedTitleBar = false;
                options.MacOS.ShowTrayIcon = true;
                options.MacOS.TrayIconSvg = "tray.svg";
                options.MacOS.TrayIconTooltip = "Spine File Manager";
                options.MacOS.CloseToBackground = true;
                options.Windows.ShowTrayIcon = true;
                options.Windows.TrayIconSvg = "tray.svg";
                options.Windows.TrayIconTooltip = "Spine File Manager";
                options.Windows.CloseToBackground = true;
            })
            .ConfigureLifecycleEvents(events =>
            {
#if IOS || MACCATALYST
                // A pairing link (spinefm://pair?…) opened on this device joins the device that showed it.
                events.AddiOS(ios => ios
                    .OpenUrl((_, url, _) => DeviceLinks.Open(url.AbsoluteString))
                    .SceneOpenUrl((_, contexts) => contexts.ToArray().Count(context => DeviceLinks.Open(context.Url.AbsoluteString)) > 0));
#endif
            });

#if IOS || MACCATALYST
        // MAUI 10's CollectionViewHandler2 lays out every row up front (compositional layout): 100 000 rows held the
        // window for 1.75 s and a jump to the end for 1.6 s; the flow-layout handler took 0.47 s and 0.08 s (Spike 2).
        builder.ConfigureMauiHandlers(h => h.AddHandler<Controls.FileListView, Microsoft.Maui.Controls.Handlers.Items.CollectionViewHandler>());
#endif
#if MACCATALYST
        builder.ConfigureMauiHandlers(h => h.AddHandler<Controls.KeySink, KeySinkHandler>());
#endif
        // A field in a capsule of its own (search) draws neither its border nor the system's focus ring, whose shape
        // differs from the capsule; the capsule shows the focus instead.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Bare", (handler, entry) =>
        {
            if (entry is not Entry { ClassId: "Bare" })
                return;
#if IOS || MACCATALYST
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
            handler.PlatformView.FocusEffect = null;
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = null;
#endif
        });
        builder.Services.AddSingleton<IFileSystemPlatform>(
#if MACCATALYST
            new MacFileSystemPlatform()
#elif WINDOWS
            new WindowsFileSystemPlatform()
#elif IOS
            new IosFileSystemPlatform()
#else
            new DefaultFileSystemPlatform()
#endif
        );
#if IOS
        FolderGrants.Load();
#endif
        builder.Services.AddSingleton<IStorageProvider, FileSystemStorageProvider>();
#if IOS || MACCATALYST
        builder.Services.AddSingleton<IStorageProvider, Services.PhotoLibraryProvider>();
#endif
        builder.Services.AddSingleton<StorageProviders>();
        builder.Services.AddSingleton(services => new Operations.OperationQueue(
            services.GetRequiredService<StorageProviders>(), new Operations.OperationJournal(Path.Combine(AppPaths.Data, "operations"))));
        builder.Services.AddSingleton(new Favorites.FavoritesStore(Path.Combine(AppPaths.Data, "favorites.json")));
        builder.Services.AddSingleton(new Workspaces.SessionStore(Path.Combine(AppPaths.Data, "session.json")));
        builder.Services.AddSingleton(new Explorer.RecentLocations(Path.Combine(AppPaths.Data, "recent.json")));
        builder.Services.AddSingleton<SessionTracker>();
        builder.Services.AddSingleton<UndoService>();
        builder.Services.AddSingleton<DeviceService>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
