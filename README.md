<img src="media/RatLogo.png" height=100 align=right>

<div>
<a href="https://patreon.com/RatScanner">
 <img src="https://img.shields.io/badge/dynamic/json?color=%23e85b46&label=Patreon&query=data.attributes.patron_count&suffix=%20patrons&url=https%3A%2F%2Fwww.patreon.com%2Fapi%2Fcampaigns%2F4117180&style=for-the-badge&logo=patreon" />
</a>

<a href="https://discord.gg/aHZf7aP" style="padding:10px">
 <img src="https://img.shields.io/discord/687549250435153930?label=Discord&logo=discord&logoColor=ffffff&color=7389D8&labelColor=6A7EC2&style=for-the-badge" />
</a>

<a href="https://github.com/RatScanner/RatScanner/releases/latest/download/RatScanner.zip">
<img src="https://img.shields.io/static/v1?&label=&message=Download&color=4FBD54&style=for-the-badge&logo=data:image/svg+xml;base64,PHN2ZyB2ZXJzaW9uPSIxLjEiIHhtbG5zPSJodHRwOi8vd3d3LnczLm9yZy8yMDAwL3N2ZyIgeG1sbnM6eGxpbms9Imh0dHA6Ly93d3cudzMub3JnLzE5OTkveGxpbmsiIHZpZXdCb3g9IjAsMCwxMDI0LDEwMjQiPgoJPGRlc2M+ZmlsZV9kb3dubG9hZCBpY29uIC0gTGljZW5zZWQgdW5kZXIgQXBhY2hlIExpY2Vuc2UgdjIuMCAoaHR0cDovL3d3dy5hcGFjaGUub3JnL2xpY2Vuc2VzL0xJQ0VOU0UtMi4wKSAtIENyZWF0ZWQgd2l0aCBJY29uZnUuY29tIC0gRGVyaXZhdGl2ZSB3b3JrIG9mIE1hdGVyaWFsIGljb25zIChDb3B5cmlnaHQgR29vZ2xlIEluYy4pPC9kZXNjPgoJPGcgZmlsbD0iI2ZmZmZmZiIgZmlsbC1ydWxlPSJub256ZXJvIiBzdHlsZT0ibWl4LWJsZW5kLW1vZGU6IG5vcm1hbCI+CgkJPHBhdGggZD0iTTUxMiw2ODIuNjdsLTI5OC42NywtMjk4LjY3aDE3MC42N3YtMjU2aDI1NnYyNTZoMTcwLjY3ek04MTAuNjcsNzY4djg1LjMzaC01OTcuMzR2LTg1LjMzeiIvPgoJPC9nPgo8L3N2Zz4=" />
</a>
</div>


# Rat Scanner

Rat Scanner is an open source companion app for [Escape from Tarkov][escape-from-tarkov].

Scan an item in your stash and instantly see what it is worth, which quests and hideout upgrades still need it and where to sell it. On top of that, Rat Scanner tracks your quest progress, shows interactive maps with extracts, keyed doors and quest locations, and can follow the game's log files to keep everything up to date on its own.

Please consider [supporting](#support-the-project) the project to help finance the backend server as well as the [API][tarkov-dev].

[Tutorial / Demo Video][demo-video] - [Frequently asked Questions][faq-page]

<img src="media/item.png" width=800px>

<br/>

## Features

- **Item scanning** – identify items by their inspect name or their inventory icon, straight from a screenshot
- **Prices** – best flea market profit (after fees), lowest buy price, best trader offer and value per slot
- **Quest & hideout needs** – see how many of an item you still need, whether it must be found in raid, and which quests require or reward it
- **Search** – search items, tasks and maps from the main window or from an in-game overlay
- **Quests** – browse all tasks grouped by trader or map, with objectives, prerequisites, rewards, needed keys and Kappa/Lightkeeper flags
- **Interactive maps** – extracts, keyed doors, transits, hazards and quest objective locations, plus your last known position
- **Progress tracking** – store progress locally or sync it with [TarkovTracker][tarkov-tracker], separately for PvP, PvE and Seasonal
- **Game log tracking** _(optional)_ – automatically complete quests, get raid notifications and detect game mode switches from the game logs
- **Minimal UI** – a small, semi-transparent window that only shows the data you care about
- **Translations** – English, German, Spanish, French, Polish, Portuguese, Russian and Chinese

<br/>

## Can I get banned for using Rat Scanner?

While Battlestate Games does not support nor is affiliated with this project, it has existed for over 5 years with over 1.000 players using it every day in their games. So far there has not been a single instance in which Rat Scanner was proven to have caused any ban.

<br/>

## How it works

The tool is entirely external. This means it is not accessing any memory of the game, like cheats do.

When you scan an item, a screenshot is taken and image processing is applied to identify the clicked item. The item is then looked up in the database and the information is shown in the main window and as an overlay over the game.

Item, quest and map data comes from [tarkov.dev][tarkov-dev], which takes the data directly from the game.

Game log tracking only reads the log files the game writes to disk. It is off by default and nothing is sent anywhere.

<br/>

## Scanning items

Your game may need to be in either `Borderless` or `Windowed` mode for the overlay to work.

There are two ways to scan an item.

### Name scanning

_Name scanning reads the name in an item's inspect window._

- Left click the magnifier icon inside the inspect window

Limitations

- Uses / durability is always assumed at 100%
- Weapons and other moddable items only show the info of the base item

### Icon scanning

_Icon scanning matches the icon of an item in your inventory or stash._

- Hold the modifier key while left clicking an item
- The hotkey can be changed in the settings (default is `Shift` + `Left Click`)

Limitations

- Weapons cannot be scanned
- Uses / durability is always assumed at 100%
- Items which share an icon with other items (especially keys) result in an uncertain match
- Icons in the top left of the stash may be mismatched since the bright light at the top of the screen interferes with them

<br/>

## Searching

Start typing in the search bar to find items, tasks and maps. Results are labelled by type and clicking one opens it. Recently viewed entries stay available as chips below the search bar.

While in game, press `N` to open the search overlay on top of the game, and `M` to jump straight to the map viewer.

<img src="media/search.png" width=800px>

<br/>

## Quests

Every task shows its trader, status, objectives, prerequisites, rewards, needed keys, XP and whether it is required for Kappa or Lightkeeper. Objectives can be ticked off by hand, or automatically through game log tracking.

The quest list (button next to the search bar) groups all tasks by trader or by map. Locked tasks can be shown or hidden.

<p>
<img src="media/task.png" width=49%>
<img src="media/quests.png" width=49%>
</p>

<br/>

## Maps

Search for a map to open it as an interactive map. Toggle extracts, keyed doors, passages and hazards, and see where your active quest objectives are. Scroll to zoom, drag to pan, or expand the map to full screen.

With game log tracking enabled, Rat Scanner places an arrow at your last known position (taken from your in-game screenshots).

<img src="media/map.png" width=800px>

<br/>

## Progress tracking

Rat Scanner needs to know your progress to tell you what you still need. You can choose where it is stored:

- **RatScanner** – saved in a file on your computer, no account needed
- **TarkovTracker** – synced with your [TarkovTracker][tarkov-tracker] account, including your team's progress

Progress is kept separately for PvP, PvE and Seasonal. In the player profile you can set your level, faction and trader loyalty levels so Rat Scanner can work out which quests are currently available to you.

<img src="media/settings-profile.png" width=800px>

<br/>

## Game log tracking

Escape from Tarkov writes log files while you play. When you enable **Read game logs** in the tracking settings, Rat Scanner follows them in the background to:

- Mark tasks as completed when the game reports them as finished
- Notify you when a raid is found, starts and ends
- Notice when you switch between PvP, PvE and Seasonal (nothing changes until you confirm)
- Show your last known position on the map

<br/>

## Minimal UI

Switch to the minimal UI by clicking the dedicated button inside the title bar.
Get back to the standard view by **double clicking** anywhere inside the window.

Background opacity as well as the data which is shown can be configured in the appearance settings, which include a live preview.

<img src="media/settings-appearance.png" width=800px>

<br/>

## Download

You can directly download the latest version [here][latest-release] or choose a specific version to download [here][releases].

After you downloaded the Zip-Archive (you only need `RatScanner.zip`) extract it anywhere on your PC and run `RatScanner.exe`.

Your screen resolution is read from the game configuration. If scanning is inaccurate, you can override it under **Settings → Advanced**.

If you have any problems please check out the [FAQ][faq-page] or join the [Discord][discord] if you need further help.

**Important:** If the tool does not seem to start, here are some [common issues][common-issues]

<br/>

## Setting up the repository for development

1. Clone the repository
2. Copy the `Data` folder from the latest release to `RatScanner\Data\`
3. _(Optional)_ Clone [RatEye][rateye-repo] and [RatStash][ratstash-repo] next to this repository. If they are found they are used instead of the NuGet packages. Pass `-p:UseLocalRatEye=false` or `-p:UseLocalRatStash=false` to opt out.

### Compiling

- Open the solution inside Visual Studio and click Build -> Build Solution
- Or run `dotnet build RatScanner/RatScanner.csproj`

### Publishing

- Run the `publish.bat` script which is inside the repository root.
- The output will be located in a folder called `publish` on the same level as the publish script.

<br/>

## Contributing

Please read `CONTRIBUTING.md` before contributing.

<br/>

## Support the project

This will help to finance the backend server as well as the [API][tarkov-dev] which provides the backend with data.

[![Patreon](https://img.shields.io/badge/dynamic/json?color=%23e85b46&label=Patreon&query=data.attributes.patron_count&suffix=%20patrons&url=https%3A%2F%2Fwww.patreon.com%2Fapi%2Fcampaigns%2F4117180&style=for-the-badge&logo=patreon)](https://patreon.com/RatScanner)
[![PayPal](https://img.shields.io/static/v1?&label=PayPal&message=Donate&color=0079C1&style=for-the-badge&logo=paypal)](https://paypal.me/MoritzScheve)

[escape-from-tarkov]: https://www.escapefromtarkov.com/
[tarkov-dev]: https://tarkov.dev/
[tarkov-tracker]: https://tarkovtracker.org/
[rateye-repo]: https://github.com/RatScanner/RatEye
[ratstash-repo]: https://github.com/RatScanner/RatStash
[latest-release]: https://github.com/RatScanner/RatScanner/releases/latest/download/RatScanner.zip
[releases]: https://github.com/RatScanner/RatScanner/releases/
[demo-video]: https://www.youtube.com/watch?v=tXoIkgXFmdA
[faq-page]: FAQ.md
[discord]: https://discord.com/invite/aHZf7aP
[common-issues]: https://github.com/RatScanner/RatScanner/blob/master/FAQ.md#program-issues-1
