# MediaElement Windows full-screen repro

A small .NET MAUI app that reproduces three Windows bugs in the full-screen button of [CommunityToolkit.Maui.MediaElement](https://github.com/CommunityToolkit/Maui) 12.0.0. It uses the released package from nuget.org.

## Run it

Requirements: Windows 10 1809 or later, and the .NET 11 SDK with the MAUI workload.

```
dotnet run --project src/FullScreenRepro/FullScreenRepro.csproj
```

You can also open `src/FullScreenRepro/FullScreenRepro.csproj` in Visual Studio and press F5. The app is unpackaged, so no certificate is needed.

The home page has one button per bug. Each page lists its steps at the top. The player's controls appear when you move the pointer over the video.

## 1. Stuck in full screen: the page closes while the video is full screen

Since .NET MAUI 9, a handler disconnects when its page is popped, and MediaElement's handler then disposes the Windows view. Apps often pop the page in code, for example when the video ends. Here a button does it after 5 seconds, which leaves time to enter full screen.

1. Open **Stuck in full screen**.
2. Press **Close this page in 5 seconds**.
3. Press the player's full-screen button.

**Expected:** when the page closes, the window leaves full screen.

**Actual:** the app stays in full screen with no title bar, showing the home page. Nothing in the app leaves full screen: the player's full-screen button went with the page, and the full-screen popup is still open but empty. Close the app with Alt+F4.

## 2. Navigation bar on the wrong page: another page opens while the video is full screen

When the video enters full screen, the toolkit hides the navigation bar of the current page. When the video leaves full screen, it shows the bar again on whichever page is current at that moment.

1. Open **Navigation bar on the wrong page** (page A, which has a navigation bar).
2. Press **Open page B in 5 seconds**.
3. Press the player's full-screen button. Page B, which hides its navigation bar, opens behind the full-screen video.
4. Press the player's full-screen button again to leave full screen.

**Expected:** page B keeps its navigation bar hidden, and page A gets its bar back.

**Actual:** page B shows a navigation bar (`Shell.NavBarIsVisible = True`). Press **Go back to page A**: page A has lost its navigation bar (`Shell.NavBarIsVisible = False`). Each page shows its value on screen.

## 3. Foreground-window fallback: the full-screen click uses another app's window

When the full-screen click can't find the window that hosts the element, it falls back to the Win32 foreground window. Pressing the button itself never reaches this path, because the element is then in a window. So this page calls the click handler, an internal method, through reflection, on an element that isn't in any window.

1. Open **Foreground-window fallback**.
2. Press **Call the full-screen click in 5 seconds**.
3. Within 5 seconds, click another app's window, for example File Explorer.

**Expected:** with no window to put in full screen, the click does nothing.

**Actual:**
- **Another app's window in front:** the click throws `System.Runtime.InteropServices.COMException: Invalid window; it belongs to other thread.` from `AppWindow.GetFromWindowId`.
- **This app's window in front** (skip step 3): the click puts this app's window in full screen, then throws `System.Runtime.InteropServices.COMException: Catastrophic failure. XamlRoot must be explicitly set for unparented popup.`

Thrown from the real button's `Click` handler, either exception ends the app. This page catches it and shows it.

## Environment used

- CommunityToolkit.Maui.MediaElement 12.0.0
- .NET MAUI 11.0.10, .NET SDK 11.0.100
- Windows 11 Pro 10.0.26200

`video.mp4` was generated with ffmpeg (`testsrc`, 2 seconds) for the toolkit's own tests.
