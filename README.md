<p align="center"><img width="600" alt="Iconbanner" src="https://github.com/user-attachments/assets/0af0187a-4484-4e44-807d-ab92dcb47972" /></p>

# <p align="center">Rapt — Dark-Room Media Player with Zero-Config RTX Super Resolution</p>

Rapt is a native Windows desktop application ***or*** standalone HTML5 video player for PC designed for an immersive dark room playback experience and to apply super resolution upscaling (like NVIDIA RTX Video Super Resolution or AMD RSR) to your local media files with zero configuration, all while remaining entirely local and privacy-respecting.


<p align="center"><img width="800" alt="EmptyPlayerPromo" src="https://github.com/user-attachments/assets/891001cb-b054-4c6b-a11e-118365eb1a1f" /></p>

***Note:*** *Rapt is not intended for mobile devices.*

## Why This Exists

Most traditional media players flex on obscure codec compatibility, then make you dig through renderer settings, nightly builds, or external shaders just to get GPU upscaling or modern visuals working. Rapt focuses on the viewing experience instead: open a local file and immediately get hardware Super Resolution, GPU-accelerated ambient edge glow that melts into a pitch-black UI, or a subtle CRT video overlay to set the perfect vibe.

Because the standalone HTML version runs directly in Chrome, Edge, or Firefox via `URL.createObjectURL` from either your downloaded copy or the live URL, you can bring videos on a flash drive to a friend's PC and take advantage of their GPU's Video Super Resolution without mucking around with installations or configuration settings. 

<p align="center"><img width="500" src="https://github.com/user-attachments/assets/10474d95-ccd6-41b4-815e-b7b35907b7e7" /></p>

<h3 align="center">
  <a href="https://crustyoldhuman.github.io/Rapt/RaptVideoPlayer.html">~Try the Rapt Video Player right now in your browser, no download required.~</a>
</h3>
<br>

Designed specifically for dark-room viewing, the green-centric color palette is friendly on your eyes. The already mentioned Ambient Glow perfectly fills in any black space when you're fullscreen. Audio playback has a trick of its own too, play a song and a mesmerizing animated audio spectrum visualizer dances along to the beat. 

It also overhauls how local video text is handled. Instead of rasterized, static text like traditional players, Rapt extracts subtitle tracks and uses modern CSS rendering. This makes your subtitles fully scalable, draggable, with complete on-the-fly timestamp syncing to instantly fix poorly timed subtitles. 

Rapt is a brutalist and clean viewing experience for your local media. Just load up your file, and enjoy. 
<br><br>

## Is Rapt for me?

- Do you want to play local videos with NVIDIA RTX Video Super Resolution (RTX VSR) without configuring VLC, MPC-HC / MPC-BE renderers, or mpv shaders? - ***YES!***
- Do you want YouTube-style Ambient Mode / Ambilight glow on your local offline videos, plus real-time edge cropping to kill burned-in black bars? - ***YES!***
- What about a CRT screen effect overlay? That sounds sick, right? - ***YES!***
- Do you want a dark-room, distraction-free media player with draggable, resizable subtitles, instant `.srt` sync adjustment, and 250% volume boost? - ***YES!***
- Do you want a **portable, zero-install browser video player** you can open on any PC with no downloads, accounts, uploads, or tracking? - ***YES!***
- Do you need a Swiss-army-knife player for exotic codecs, Blu-ray menus, DVD ISO images, or lossless Dolby/DTS bitstreaming? - ***Then, NO!*** (VLC, mpv, or MPC-HC are built for that—Rapt targets standard `.mp4`, `.mkv`, `.webm`, and common audio formats.)

## Other Bells & Whistles

- **Accent Colors:** Color your Rapt Player any shade you like. Access the setting in the "Controls & Info" link in the bottom right corner of the Rapt window (hover to see).
<p align="center"><img width="600" src="https://github.com/user-attachments/assets/f3c8f794-d9fe-4887-952e-177ee9cbd903" /></p>

- **Video Scaling:** Because low-res videos look tiny natively, the size slider lets you blow the video up to 5x so you can actually enjoy the hardware upscaling on a large monitor without needing to go full screen.

- **Immersive Ambient Glow:** A performance-friendly, GPU-accelerated "ambilight" effect that maps the edges of your cropped video onto the background using CSS masks and blur filters. Includes intensity slider when active.
<p align="center"><img width="600" alt="GlowPromo" src="https://github.com/user-attachments/assets/720f611b-d849-471f-97d1-62e534ab8bb3" /></p>
 
- **Edge Cropping:** Burned in black edges ruin the ambient glow effect, and upscalers waste resources trying to process encoded black letterbox bars. Rapt lets you crop the edges in real-time to fix both of these problems.

- **CRT Filter:** Crank up the nostalgia by enabling the CRT filter on old videos--looks great on old cartoons
<p align="center"><img width="600" alt="CRTPromo" src="https://github.com/user-attachments/assets/c8904089-9510-466c-b485-c4c903f10f43" /></p>
  
- **Playlist Manager:** Load multiple videos and save/load your playlists for continuous playback. Drag-and-drop your media to re-sort your list. Saving/loading is only supported on Windows app. 

- **250% Audio Amplification:** Boosts your volume limit by using the Web Audio API `GainNode`, allowing you to turn up quiet audio tracks up to 2.5x their volume.

- **Three sound modes:** Right click on the player to access three new sound modes, Night Mode to keep things hushed, Boost Voices to make things easier to understand, and Boost All for videos encoded too quietly. 

- **Smart Window Fitting:** A dedicated **Fit to Page** toggle that automatically calculates your page height and scales the video to utilize the maximum available screen real estate.

- **Drag & Drop loading, and "Open with..." explorer support:** (Windows app only) Integrated with Windows so you can set it as the default program or open files with it specifically. 

- **Responsive Default Audio Visualizer:** See your audio dance and react in a gorgeous, smooth spectrum visualizer whenever audio is played. Bonus: Supports the "Glow" feature for an even more dynamic effect.

<p align="center"><img width="600" alt="VisualizerPromo" src="https://github.com/user-attachments/assets/a82ae521-8325-42e3-9773-909b5c6974cd" /></p>

- **Advanced Subtitle Engine:**

  * **Native Demuxing (Windows App):** Automatically extracts embedded subtitles directly from `.mkv` and `.mp4` containers.
  * Drag-and-drop `.srt` support with on-the-fly `.vtt` conversion.
  * Dual-load support: Load a video and its partner `.srt` file at the same time, even when adding multiple videos to the playlist at once. Just make sure the `.srt` and the video file share the same filename. 
  * Real-time Subtitle Sync: To adjust the subtitle sync settings, click or scroll the **+** / **-** to fix out-of-sync text.
  * Draggable subtitles (click and move subtitle text anywhere on the screen).
  * Adjustable subtitle font size.

- **Supports Video, Audio, & Subtitles:** Plays `.mp4`, `.m4v`, `.mov`, `.webm`, and `.mkv` video files (codec dependent), and doubles as an audio player for `.mp3`, `.m4a`, `.aac`, `.wav`, `.ogg`, and `.flac` files. Supported subtitle formats include `.srt` and `.vtt`.<br>
  **Note:** The Windows app version utilizes the native OS Media Foundation to expand codec compatibility (such as [HEVC](https://apps.microsoft.com/detail/9n4wgh0z6vhq), [AV1](https://apps.microsoft.com/detail/9MVZQVXJBQ9V), [VP9](https://apps.microsoft.com/detail/9N4D0MSMP0PT), and [MPEG-2](https://apps.microsoft.com/detail/9N95Q1ZZPMH4)).

- **100% Local & Private:** Runs entirely in your browser via `URL.createObjectURL`. No servers, no tracking, no uploads. The only thing it does on the internet is checks GitHub for updates once when it's loaded. 

- **Cherries on top:**
  * Scroll-wheel support for volume, size, and cropping values
  * Loop toggling for background media
  * Auto-hiding, distraction-free UI & mouse cursor
  * Checks GitHub for new version on startup (when installed with the setup program or when using a saved `.html` file).
 
## Requirements

* For Super Resolution: A PC with a graphics card that supports super resolution (I have not been able to test this on an AMD gpu or Intel setups. If you can, please let me know! Those should work, too--they should use the same piping to get the Super Resolution to work as nvidia since they all need to triggered by the same websites)
* A video file to play
* A screen to play it on, ideally with some speakers attached
* A browser that supports HTML5
* A brain, but does not need to be particularly good

## How to Use

**Windows App Version (Recommended: Better file support, saved playlists, & OS integration):**
<p align="left"><a href="https://apps.microsoft.com/detail/9p074tf9rtj2?referrer=appbadge&mode=full" target="_blank"  rel="noopener noreferrer">
	<img src="https://get.microsoft.com/images/en-us%20dark.svg" width="250"/>
</a></p>

**Manual Installation via GitHub (Same as Windows Store version, but no automatic updates):**
1. Download the Rapt Setup file under Assets for the [Current Release](https://github.com/crustyoldhuman/Rapt/releases)
2. Install the application or run the installer and follow the instructions there, then launch Rapt.
3. Click "Load Media" in the top toolbar and select a `.mp4` or `.mkv` file to play it in Rapt, or drag and drop media files into the application window. 

**Standalone Portable HTML Version:**
1. Download `RaptVideoPlayer_vX.X.X.X.html` by going to the [Release Page](https://github.com/crustyoldhuman/Rapt/releases).
2. Open `Rapt.html` in your browser of choice (Firefox/Chrome/Edge recommended for RTX VSR).
3. Drag and drop any `.mp4`, `.mkv`, or `.webm` file into the browser window.
4. Drag and drop an `.srt` file to load subtitles (embedded subtitles require the Windows App version).

**Standalone HTML Live Link:**
<h3 align="center">
  <a href="https://crustyoldhuman.github.io/Rapt/RaptVideoPlayer.html"> > > > https://crustyoldhuman.github.io/Rapt/RaptVideoPlayer.html < < < </a>
</h3>
The URL above will ALWAYS point to the most recent version of Rapt Media Player. That means you can access Rapt from any computer with a browser and an internet connection for instant, immersive local media playback with full VSR support without any downloads or installation required

## Shortcuts & Controls
- **Spacebar** / **K:** **Play** / **Pause**
- **Single Click on player:** **Play** / **Pause**
- **Arrow Left** / **Right:** Skip backward / forward 5 seconds
- **J** / **L:** Seek backward / forward 10 seconds
- **Arrow Up** / **Down:** Increase / Decrease volume
- **M:** Toggle Mute
- **F:** Toggle Fullscreen
- **C:** Toggle Captions / Subtitles
- **R:** Toggle Repeat / Loop Mode
- **N:** Next Track (if playlist is active)
- **P:** Previous Track (if playlist is active)
- **T:** Toggle Fit to Page
- **I:** Toggle Always-on-top mode (pop-out player)
- **Scroll Wheel (over inputs):** Adjust volume, zoom, sync offsets, and cropping pixel by pixel
- **Click & Drag (Subtitles):** Reposition subtitles anywhere on the screen

## Known Limitations

- In the standalone HTML version, `.srt` files are required for subtitles. Embedded subtitles will not work natively in browsers, but they are fully supported in the Windows App version.

- The HTML version basically requires `.mp4` file videos. It does accept `.mkv` depending on how it was encoded, but it's a crap shoot and not worth the gamble imo. The windows app version handles way more filetypes by utilizing the windows codecs. TL;DR: The portable version is not the recommended version, but is great in a pinch. 

- The ambilight glow effect will look wonky if there are any black edges or bars permanently embedded into a playing video file. Use the edge cropping tool to fix this.

- Super Resolution via GPU processing inherently requires the playing video to be actively scaled up. In other words if your video is playing at 100% scale, it will not activate your VSR. This is also how YouTube, etc work. Increase the video size above 100% to activate super resolution. 

- I am unsure if this supports upscaling via AMD or not, because I have no access to an AMD GPU. If anyone can tell me if this works or not, that'd be great!

- DVD playback is not supported because I cannot afford the required licensing to distribute software that utilizes those formats. 

## Technical Stack

- **Frontend:** Vanilla HTML5, CSS3, and JavaScript utilizing the native `<video>` and `<track>` APIs, Canvas API, and File API.
- **Windows App Host:** WinUI 3 (C#) desktop application with OS-level file associations.
- **Engine:** WebView2 Chromium edge utilizing URL separation to isolate media pipelines and preserve DirectComposition Hardware Overlay fast-paths.
- **Media & Subtitle Demuxing:** Bundled FFmpeg 9.1 CLI for in-memory embedded subtitle extraction (WebVTT) and on-demand secondary audio track extraction (Windows app only).

## Privacy Policy

<details>
<summary>Click to view privacy policy</summary>

Privacy Policy for Rapt Video Player

Effective Date: October 22, 2026

1. Overview

This Privacy Policy applies to the "Rapt Video Player" (Rapt) application ("the App") developed by crustyoldhuman ("we," "us," or "our") for Windows. We are committed to protecting your privacy and ensuring a secure multimedia experience.

2. Data Collection and Usage

Rapt is designed to function strictly as a local media player.

No Personal Data Collected: We do not collect, store, share, or transmit any personal information, user accounts, or usage telemetry to our servers or any third parties.

Local File Processing: The App requires access to your local file system to open and play standard media files (such as .mp4, .mkv) and subtitle files (.srt) that you explicitly choose to load. All media processing, playback, and subtitle rendering occurs locally on your device. Your files are never uploaded to the internet by the App.

Local App Storage: To preserve preferences across sessions, the App stores user settings, playback resume timestamps, saved playlist file paths, and temporary extracted audio track caches locally on your device. This data never leaves your device and can be cleared by deleting the App's local data folder (%LocalAppData%\Rapt) or uninstalling the App.

3. Required OS Capabilities

The App requests specific Windows capabilities (such as internetClient and runFullTrust) solely to facilitate its internal architecture, including initializing the local WebView2 environment and routing audio/video streams through the local user interface. These permissions are not used to track you or harvest personal data.

4. Update Checks (Non-Store Releases Only)

Unpackaged desktop and web versions send a read-only request to [https://api.github.com/repos/crustyoldhuman/Rapt/releases/latest](https://api.github.com/repos/crustyoldhuman/Rapt/releases/latest) on startup to check for newer releases. This check is disabled in the Microsoft Store build.

5. Third-Party Components

Rapt utilizes the Microsoft Edge WebView2 runtime to render its user interface. While the App itself does not collect data, WebView2 is a Windows component governed by Microsoft. Standard diagnostic and telemetry data collected by the Windows operating system and WebView2 are handled according to the Microsoft Privacy Statement.

6. Changes to This Policy

We may update this Privacy Policy periodically to reflect changes in the App's functionality or Microsoft Store requirements. Any updates will be reflected by the "Effective Date" at the top of this page.

7. Contact Us

If you have any questions or concerns regarding this Privacy Policy or how your local data is handled, please contact the developer via the support link provided in the Microsoft Store listing.

</details>

## License & Third-Party Notices

- **Rapt:** Licensed under the [GNU General Public License v3.0](LICENSE.txt) with no warranty.
- **FFmpeg 9.1 (Windows App Only):** Bundles `ffmpeg.exe` (`9.1-essentials_build-www.gyan.dev`), licensed under the GNU GPL v3.0 or later.
  - Exact Source Commit: https://github.com/FFmpeg/FFmpeg/commit/74e4393595
  - Official Release Tarball: https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz
  - Gyan.dev Release Build Archive: https://github.com/GyanD/codexffmpeg/releases
- **Microsoft Components (Windows App Only):** Bundles Microsoft Edge WebView2 (`1.0.4314.35`, BSD 3-Clause) and Microsoft Windows App SDK (`2.5.1`, Microsoft Software License Terms). Proprietary Microsoft runtime binaries are governed solely by Microsoft's license terms and are not licensed under the GNU GPL.
- Full third-party license texts, notices, and FFmpeg build flags are provided in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

</details>

## Shameless Plugs

<h3><p align="center">Gaming Streams</h3></p>
<p align="center">I stream games no one cares about to a tiny audience on Twitch & YouTube. If you like yammering people, weird games, and custom stream interactions, check me out:
<p align="center"><img width="125" alt="crustyoldhuman avatar" src="https://github.com/user-attachments/assets/e4de8e77-57ed-4a98-8f70-d2c7246ca553" /></p>

<p align="center">https://www.youtube.com/@crustyoldhuman</p>
<p align="center">https://www.twitch.tv/crustyoldhuman</p>

<h3><p align="center">ProperDim</h3></p>
<p align="center">A screen brightness management and automation utility I designed specifically for PCs running on HDTVs so you have better control over your brightness levels without messing with your TV's terrible settings menu. Works on regular monitors as well. Includes hotkeys, state recovery, and custom minimum brightness settings.

<p align="center"><img width="400" alt="ProperDim Banner" src="https://github.com/user-attachments/assets/bae3ad72-5907-4276-b488-631919e46f79" /></p>
<p align="center">GitHub page: https://github.com/crustyoldhuman/ProperDim</p>
<p align="center">Microsoft Store (automatic updates): https://apps.microsoft.com/detail/9p4lhj799hxm</p>

<h3><p align="center">SkyPeek</h3>
<p align="center">Fully featured weather app that lives in your system tray. Live radar, 10-day forecast, Hourly forecast, Daily Summary, Air Quality info, tons of customization options, and a minimal design. 
<p align="center"><img width="400" src="https://github.com/user-attachments/assets/e8208072-1a0b-4c20-afed-74bae111e8a4" /></p>
<p align="center">GitHub repo: https://github.com/crustyoldhuman/SkyPeek</p>
<p align="center">Microsoft Store: https://apps.microsoft.com/detail/9P074TF9RTJ2</p>

---
*Rapt was created with love by [crustyoldhuman](https://github.com/crustyoldhuman)*
