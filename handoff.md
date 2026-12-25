# Shelf: handoff

## What it is
Shelf is a Windows game launcher for Roblox, like Steam or Lutris. It's written in C# with WPF (`net10.0-windows`) and uses no NuGet packages. The project is in `C:\Users\Adam\Downloads\Shelf`.

## Goal
A good-looking place to find, organise and start Roblox games. It is **only a launcher**: not a bootstrapper and not a hack. Roblox stays installed as normal, and Shelf starts games through `roblox://` links.

## Features
- Tabs for the library, recently played, favorites, most played and recommended (based on the genres you play and favorite).
- Search by name, place ID or game link.
- "Pick best server", using server ping, server FPS and player count.
- Play time tracking. When you leave a game for the Roblox home screen, Shelf closes Roblox and comes back.
- A random thumbnail banner (not the icon) across the top. It follows the card you click or the game you play.
- "Open roblox studio?" opens Studio, then closes Shelf.
- Slide and fade transitions, button press animation, click sound and looping music.
- Settings menu with saved on/off switches for music and click sounds. Music pauses during a game.

## Files
| File | What's in it |
|---|---|
| `MainWindow.xaml` | Layout, styles, animations, settings popup |
| `MainWindow.xaml.cs` | Tabs, search, banner, play tracking |
| `Roblox.cs` | Game data, saving, Roblox web APIs, launching, Studio |
| `Sound.cs` | Music and click playback |
| `StartMenu.cs` | Start menu shortcuts |
| `Shelf.csproj` | Build settings, embeds the two MP3s |
| `click.mp3`, `coolassmusicimade.mp3` | Your sounds. Both must sit next to `Shelf.csproj` |
| `App.xaml`, `App.xaml.cs` | App entry point |

Saved data is in `%APPDATA%\Shelf`: `library.json`, `settings.json` and copies of the MP3s.

## Run it
```
cd C:\Users\Adam\Downloads\Shelf
dotnet run
```

## Watch out
- Every start, Shelf points its Start menu shortcut at the exe you're running (including a `dotnet run` build). It also moves the "Roblox Player" shortcut into `%APPDATA%\Shelf`. Move it back to undo that.
- Leaving a game is detected from a line in Roblox's log (`leaveUGCGameInternal`). A Roblox update could break this.
- The server ping is the server's average, not yours.
- The Roblox web APIs can rate limit or change.

## Do
- Keep it a launcher.
- Keep the code small, using what .NET and WPF already provide.
- Show errors in the status line so the app stays open.
- Copy every changed or new file into the project before building.
- Build and test on Windows after each change.

## Don't
- Don't turn it into a bootstrapper, hack or client modification.
- Don't use the game icon for the banner.
- In XAML, don't put a property such as `Grid.ColumnDefinitions` between child elements (error MC3088).
- Don't treat "the C# type-checks" or "the XML parses" as proof that it builds.
- Don't rename an MP3 without updating `Shelf.csproj` and `Sound.cs`.

## What worked, and what broke
- **Worked:** type-checking the C# on Linux against the Windows DLLs in `bin`, with stand-ins for the XAML controls. This doesn't check the XAML or run the app.
- **Fixed:** error MC3088, by moving the column definitions above the banner.
- **Replaced:** code-generated sounds, with your two MP3s.

## Where things stand
The last build shown failed with CS1566 because `click.mp3` wasn't in the project folder. The fix is to copy both MP3s there. A successful build after that hasn't been confirmed.

Still to test on Windows: banner layout, animations, both sounds, settings saving and the Studio link.
