using System.Reflection;
using CommunityToolkit.Maui.Core.Views;
using CommunityToolkit.Maui.Views;
using Microsoft.UI.Windowing;

namespace FullScreenRepro;

static class Ui
{
	public static Label Header(string text) => new() { Text = text, FontSize = 16 };

	public static Label Status() => new() { FontAttributes = FontAttributes.Bold };

	public static MediaElement Player() => new()
	{
		Source = MediaSource.FromResource("video.mp4"),
		ShouldAutoPlay = true,
		ShouldLoopPlayback = true,
		ShouldShowPlaybackControls = true,
		HeightRequest = 300
	};

	public static ScrollView Stack(params IView[] views)
	{
		var stack = new VerticalStackLayout { Padding = 20, Spacing = 12 };
		foreach (var view in views)
		{
			stack.Children.Add(view);
		}

		return new ScrollView { Content = stack };
	}

	public static async Task CountDownAsync(Label status, string message)
	{
		for (var seconds = 5; seconds > 0; seconds--)
		{
			status.Text = $"{message} ({seconds} s)";
			await Task.Delay(1000);
		}
	}
}

public class MainPage : ContentPage
{
	public MainPage()
	{
		Title = "MediaElement full-screen repro";

		var version = typeof(MediaElement).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

		Content = Ui.Stack(
			Ui.Header("Each page shows one Windows bug in the full-screen button of CommunityToolkit.Maui.MediaElement. Open a page and follow its steps."),
			new Label { Text = $"CommunityToolkit.Maui.MediaElement {version}" },
			NavigationButton("Stuck in full screen: the page closes while the video is full screen", () => new PageClosedWhileFullScreenPage()),
			NavigationButton("Navigation bar on the wrong page: another page opens while the video is full screen", () => new NavigationBarPageA()),
			NavigationButton("Foreground-window fallback: the full-screen click uses another app's window", () => new ForegroundFallbackPage()));
	}

	Button NavigationButton(string text, Func<Page> createPage)
	{
		var button = new Button { Text = text, LineBreakMode = LineBreakMode.WordWrap };
		button.Clicked += async (_, _) => await Navigation.PushAsync(createPage());
		return button;
	}
}

// Since .NET MAUI 9 a handler disconnects when its page is popped, and MediaElement's handler then disposes the Windows view. An app pops the
// page in code, for example when the video ends; here a button does it after 5 seconds, so there is time to enter full screen.
public class PageClosedWhileFullScreenPage : ContentPage
{
	public PageClosedWhileFullScreenPage()
	{
		Title = "Stuck in full screen";

		var status = Ui.Status();
		var closeButton = new Button { Text = "Close this page in 5 seconds" };
		closeButton.Clicked += async (_, _) =>
		{
			closeButton.IsEnabled = false;
			await Ui.CountDownAsync(status, "Press the player's full-screen button now");
			await Navigation.PopAsync();
		};

		Content = Ui.Stack(
			Ui.Header("1. Press \"Close this page in 5 seconds\".\n2. Press the full-screen button of the player (move the pointer over the video to show the controls).\n3. When the page closes, the app stays in full screen with no title bar, and nothing in it leaves full screen: the player's full-screen button went with the page. Press Alt+F4 to close the app."),
			closeButton,
			status,
			Ui.Player());
	}
}

// The toolkit hides the navigation bar of the current page when the video enters full screen, and shows it again on the page that is current when
// the video leaves full screen. Page B opens while the video is full screen, so B gets the bar and A keeps it hidden.
public class NavigationBarPageA : ContentPage
{
	readonly Label navigationBarState = new();

	public NavigationBarPageA()
	{
		Title = "Page A";
		Shell.SetNavBarIsVisible(this, true);

		var status = Ui.Status();
		var openButton = new Button { Text = "Open page B in 5 seconds" };
		openButton.Clicked += async (_, _) =>
		{
			openButton.IsEnabled = false;
			await Ui.CountDownAsync(status, "Press the player's full-screen button now");
			status.Text = string.Empty;
			openButton.IsEnabled = true;
			await Navigation.PushAsync(new NavigationBarPageB());
		};

		PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == Shell.NavBarIsVisibleProperty.PropertyName)
			{
				ShowNavigationBarState();
			}
		};
		ShowNavigationBarState();

		Content = Ui.Stack(
			Ui.Header("1. Press \"Open page B in 5 seconds\".\n2. Press the full-screen button of the player (move the pointer over the video to show the controls).\n3. Page B opens behind the full-screen video. Press the player's full-screen button again to leave full screen.\n4. Page B now has a navigation bar it did not have. Go back: page A has lost its navigation bar."),
			navigationBarState,
			openButton,
			status,
			Ui.Player());
	}

	void ShowNavigationBarState() => navigationBarState.Text = $"Page A: Shell.NavBarIsVisible = {Shell.GetNavBarIsVisible(this)} (should be True)";
}

public class NavigationBarPageB : ContentPage
{
	readonly Label navigationBarState = new() { FontAttributes = FontAttributes.Bold };

	public NavigationBarPageB()
	{
		Title = "Page B";
		Shell.SetNavBarIsVisible(this, false);

		var backButton = new Button { Text = "Go back to page A" };
		backButton.Clicked += async (_, _) => await Navigation.PopAsync();

		PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == Shell.NavBarIsVisibleProperty.PropertyName)
			{
				ShowNavigationBarState();
			}
		};
		ShowNavigationBarState();

		Content = Ui.Stack(
			Ui.Header("Page B hides its navigation bar."),
			navigationBarState,
			backButton);
	}

	void ShowNavigationBarState() => navigationBarState.Text = $"Page B: Shell.NavBarIsVisible = {Shell.GetNavBarIsVisible(this)} (should be False)";
}

// When the full-screen click can't find the window that hosts the element, it falls back to the Win32 foreground window. A click on the button
// itself never gets there (the element is then in a window), so this page calls the click handler, an internal method, through reflection on
// an element that is in no window, with another app's window in front.
public class ForegroundFallbackPage : ContentPage
{
	public ForegroundFallbackPage()
	{
		Title = "Foreground-window fallback";

		var status = Ui.Status();
		var runButton = new Button { Text = "Call the full-screen click in 5 seconds" };
		runButton.Clicked += async (_, _) =>
		{
			runButton.IsEnabled = false;
			await Ui.CountDownAsync(status, "Click another app's window now, for example File Explorer");
			status.Text = CallFullScreenClickOfAnElementInNoWindow();
			runButton.IsEnabled = true;
		};

		Content = Ui.Stack(
			Ui.Header("1. Press \"Call the full-screen click in 5 seconds\".\n2. Click another app's window within 5 seconds, so it is the foreground window.\n3. Come back: the click threw \"COMException: Invalid window; it belongs to other thread\" from AppWindow.GetFromWindowId. From the real button's Click handler an exception ends the app; here it is caught and shown.\nLeave this app in front instead, and the click puts this app's window in full screen, then throws \"XamlRoot must be explicitly set for unparented popup\"."),
			runButton,
			status);
	}

	static string CallFullScreenClickOfAnElementInNoWindow()
	{
		var platformElement = new Microsoft.UI.Xaml.Controls.MediaPlayerElement();
		platformElement.SetMediaPlayer(new Windows.Media.Playback.MediaPlayer());
		using var view = new MauiMediaElement(platformElement);

		var onFullScreenButtonClick = typeof(MauiMediaElement).GetMethod("OnFullScreenButtonClick", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new MissingMethodException(nameof(MauiMediaElement), "OnFullScreenButtonClick");

		string outcome;
		try
		{
			onFullScreenButtonClick.Invoke(view, [null, null]);
			outcome = "The full-screen click threw nothing.";
		}
		catch (TargetInvocationException exception) when (exception.InnerException is Exception inner)
		{
			outcome = $"The full-screen click threw {inner.GetType().FullName}: {inner.Message.Trim()}";
		}

		// When this app's window was in front, the fallback put it in full screen (and then threw, because the element's popup has no XamlRoot)
		var mainWindow = Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
		if (mainWindow?.AppWindow is AppWindow appWindow && appWindow.Presenter.Kind is AppWindowPresenterKind.FullScreen)
		{
			appWindow.SetPresenter(AppWindowPresenterKind.Default);
			outcome += "\nThis app's window was the foreground window, so the click put it in full screen. This page took it out again.";
		}

		return outcome;
	}
}
