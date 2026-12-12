# Changelog

All notable changes to jGlancer for Windows. Versions are `major.minor.patch`: the minor number grows with new
features or something removed, the patch number with fixes; the version changes with each published release.

## 0.7.0 — 2026-12-12

- New look: near-black surfaces, cool greys and a blue accent (the old lavender is still
  in Settings ▸ Appearance), one system of corners (12 for menus, cards and panels, 8 for buttons, fields and rows),
  round icon buttons, Settings in numbered cards, section
  labels in a wide mono type, and softer, wave-like motion: files, Settings and Get Info come in as a wave, menus fade
  in, the chosen option glides (off with Reduce motion). The playhead is orange, the color of what plays now.
- New: the song's text beside the cover in the audio player (L or the new button): synced text follows the song line by
  line, timed words light up as they are sung, a click on a line plays from it. The text comes from a .lrc file of the
  same name beside the song, from the song's tags, or, if you allow it, from lrclib.net (only the song's title, artist,
  album and length are sent; Settings ▸ Playback). When the song's tags find nothing there, one more search by artist
  and title.
- New: with the song's text shown, the text (and, if you like, the cover) turns toward the window's middle in
  perspective and grows with the window (Settings ▸ Appearance ▸ Effects: Off, Text, or Text and cover).
- New: a live backdrop behind songs: large slow waves in the cover's colors (without a cover, the accent color and
  gray) that the song's bass pushes and brightens (Settings ▸ Appearance ▸ Effects; on with Beauty). It runs up under a
  clear title bar, its bass fades in once the song is read, and its frame rate can be chosen.
- The song player's buttons fade away when idle with the top bar; the timeline stays.
- Files selected or cleared with a click fade in and out (the keys still select at once).
- Fixed: songs and videos stopped, looped or moved on a few tenths of a second before their end, and the playhead
  stopped just short of it.
- Fixed: with the live backdrop on, every menu and tooltip froze the app for seconds; menus could also flash whole for
  a frame before fading in.
- Fixed: changing the theme while a song's text was shown closed the app.
- Fixed: after a click on a song's line the text and the playhead could jump back for a moment.
- Fixed: "No text for this song" blinked on every song.
- Fixed: the pointer and the viewer's controls vanished while a photo's context menu was open.
- Fixed: after a theme change some colors (the files, hovered buttons) followed only later.
- Fixed: Quick Preview closed over a hidden preview pane stayed "playing" in Windows' media controls, and a Space right
  after it opened could close it again at once.

## 0.6.8 — 2026-12-11

- Fixed: opening a song could freeze the app for good while Windows' media controls (or a taskbar add-on listing what
  plays) did not answer; the song now plays at once and shows in Windows' controls when Windows is ready.

## 0.6.7 — 2026-12-11

- New: the library can show its files in columns, as Finder's column view (View ▸ as Columns, Ctrl+Shift+3, or the new
  button beside the grid and list buttons): each folder chosen opens in the next column, the chosen file shows in the
  preview pane; arrow keys move up and down a column and between columns, and a column's edge can be dragged wider.

## 0.6.6 — 2026-12-10

- New: Export Audio… in a video's menu saves its sound as M4A, WAV or FLAC; a video with several audio tracks lets you
  tick which, each saved as its own file.
- New: Convert… in the menu of photos, videos and songs: photos to JPEG, PNG, WebP, AVIF or TIFF (smaller sizes too;
  the date taken and camera details stay in JPEG and TIFF), videos to MP4 (H.264, HEVC or AV1, on the graphics card when
  it can) or their sound alone, songs to MP3, M4A, Opus, FLAC or WAV. New files go beside the originals or into a chosen
  folder and never replace anything; Ctrl+Z moves them to the Recycle Bin.
- New: "Convert with jGlancer" in Explorer's menu for media files (when jGlancer is registered with Explorer in
  Settings → Windows), for any number of files.
- New: resting the pointer on a video's seek bar shows the frame at that time above it, with the time.
- New: rest the pointer on a video's tile for a moment, then move it across: the tile plays through the video's
  frames, with the time in its badge.
- New: Copy Text (Ctrl+Shift+T) copies the text in a photo. In the photo viewer the text button marks the text on the
  photo itself: drag across it to select, Ctrl+C or Copy to copy. Windows reads it offline, in each language it has
  text recognition for; unusual fonts and handwriting may come out wrong.
- New: the song that plays shows in Windows' media controls (the volume flyout, the lock screen, taskbar widgets)
  with its title, artist, album, cover and progress; their play, pause, next, previous and seek bar control it.
- New: when a library folder holds folders jGlancer cannot read (no access, or names it cannot use), the status bar
  names the first of them and how many more; its tooltip lists them. Before, they were left out without a word.
- Changed: a segment dragged out of a player is a copy kept in %LOCALAPPDATA%\jGlancer\Dragged Segments, so DaVinci
  Resolve and other editors keep finding it; the app never removes these copies.
- Changed: new icons throughout, in one style: Material Symbols Sharp (sharp corners, solid shapes); the segment's
  export button has a short arrow.
- Changed: short animations: the search field opens out of its button, files fade in when another folder shows,
  unfolded subfolders, Settings sections, the photo viewer and menus fade in, buttons fade their hover colour. Reduce
  Motion (Settings) or Windows' animation effects off turn them off.
- Changed: a folder that contains folders already in the library can be added: they become part of it, with their
  flags, albums and details, and leave the sidebar until it is scanned. A folder inside a library folder still is not
  added; the message says which library folder holds it.
- Faster: a HEIC photo opens about twice as fast in the viewer; its neighbours are prepared after it, not beside it.
- Faster: adding or rescanning a folder with thousands of subfolders takes about half the time.
- Fixed: with Windows' display scaling above 100 % the size map showed an enlarged part of itself under misplaced outlines.
- Fixed: clicking the grid or list button that was already on turned its highlight off.
- Fixed: in the list view files could not be dropped onto a folder row; they now move or copy there as on the sidebar,
  and a folded folder held under the drag unfolds.
- Fixed: music often clicked as a new file started; sound now fades in over its first 15 ms.
- Fixed: sound still clicked when it started in the middle of a file: after a click on the seek bar or the waveform,
  when a song went on in the mini player, or a preview's video in the player.
- Fixed: holding Space a little too long opened and closed Quick Preview over and over.
- Fixed: a tooltip could cover its own button; tooltips now sit under their control (sidebar rows: to the right).
- Fixed: one file or folder whose name holds half an emoji (cut short by the program that made it) could stop a big
  folder from being added, or leave out every folder scanned after it. Such a name is now skipped and the rest is added.
- Fixed: folders that Explorer shows but that have the System attribute (often those with a custom icon) were left out
  of the library with everything inside them.
- Fixed: folders whose names end with a dot or a space (made on a Mac or a NAS) were left out of the library with
  everything inside them.

## 0.6.4 — 2026-11-27

- New: a size map. View ▸ Show Size Map (Ctrl+Alt+T) shows the folder's files as rectangles by size, folders inside folders, colored by kind; hover names a file, a click selects it, a double-click opens a file or shows a folder.
- New: the preview and the size map can each sit right of the files or under them: the button in their header moves them, swapping places with the other.
- New: the sidebar folds into a narrow strip of icons (Ctrl+B, View ▸ Show Sidebar, or its button), and by itself in a narrow window; resting the pointer on the strip opens it over the files. The window can now be narrower.
- New: a library folder can have its own icon: right-click it ▸ Folder Icon… for a symbol, an emoji or a picture, or right-click a photo ▸ Use as Folder Icon.
- New: Split into Stems… → 2 stems: just the vocals and the instrumental (the song without its vocals, a backing track);
  added together they give the song back. It uses the 4-stem model, so there is nothing new to download.
- New: High Quality for 2 stems: a much cleaner instrumental and vocals with the Mel-Band RoFormer model, an optional
  download (462 MB, or 918 MB full). It is slow and loads the computer heavily (the window says so): on a GeForce GTX 1070 about 1.2 times the song's length.
- Fixed: the frosted top bar left the files under its two ends unblurred.

## 0.6.1 — 2026-11-20

- New: Quick Preview shows photos and videos on the whole window; the name row and a video's controls (play, timeline,
  volume, full screen) lie over the picture, translucent and lightly blurred, and fade out when the pointer leaves.
- New: a pin in Quick Preview keeps it above every window, or lets other windows cover it.
- New: right-click a subfolder in the sidebar → Hide from Library; Settings → Library shows it again.
- New: Settings → Library → Small Files hides files smaller than 1, 10, 50 or 100 KB, such as icons.
- Changed: a photo opens sharp: the thumbnail no longer stands in while it decodes, unless that takes long.
- Changed: Key · BPM shows in the accent color while a song plays at another speed or pitch.
- Fixed: Space sometimes did not play or pause the player.
- Fixed: opening Quick Preview on a video showed its thumbnail stretched and frozen for a moment.
- Fixed: a video as large as the one before it could play without its picture; Quick Preview opens videos faster.

## 0.6.0 — 2026-11-13

- New: a list view. View ▸ as Grid / as List (Ctrl+Shift+1 / Ctrl+Shift+2) or the two buttons in the top bar: Name with
  a small thumbnail, Date Modified, Size and Kind; click a header to sort, drag its edge to size it, drag it to move it;
  subfolders unfold in place. The size slider sets the row height while the list shows.
- New: animated GIFs and PNGs play in the viewer, the preview pane and Quick Preview.
- New: files kept only in the cloud (OneDrive, Dropbox and other cloud folders) are no longer downloaded by browsing:
  they show a cloud and download when opened in a viewer.
- New: the library's top bar lies over the files as frosted glass, and the status bar is a small bubble at the bottom.
- New: Settings → Appearance → Effects → See through the photo viewer (needs Windows' transparency effects).
- New: the mini player has Loop and Play Next, and follows its songs when the next one starts by itself.
- New: Get Info and the preview's details end with Key · BPM, or "detect" to find them.
- Changed: photos with a wide-gamut color profile (every iPhone photo) show their true colors in thumbnails and the
  viewer. Thumbnails are made again once.
- Changed: kind filters are inverted while on; a selection shows at once, without a fade; toasts fade in and out.
- Changed: the key and tempo panel and its buttons keep their size; the button no longer adds "+2".
- Changed: the preview and the sidebar make room in a narrow window; Quick Preview never hides its controls.
- Changed: the automatic filmstrip hides when the pointer goes down to the controls.
- Changed: a drawn export icon; a video's waveform is lower.
- Changed: library folders on a disk plugged in or ejected go online and offline at once.
- Changed: `.ts` files are no longer taken for video (they are usually TypeScript).
- Fixed: a library that could not be opened (no permission, a full disk) was replaced by its backup; now the app says
  so and leaves it alone.
- Fixed: a photo smaller than the window first filled it, then shrank.
- Fixed: a Replace that failed left the replaced file in the Recycle Bin.
- Fixed: short searches matched other letter cases in Latin letters only.
- Fixed: thumbnails and covers could come out blurred: small icons from Windows' thumbnail cache were taken as
  thumbnails. Thumbnails are made again once.

## 0.5.4 — 2026-11-03

- New: frosted glass as the app's material: menus, drop-downs, tooltips, the key and tempo panel, toasts, progress
  panels and the viewers' bars show what is behind them blurred. Settings → Appearance → Effects turns it off.
- New: the audio player's Key · BPM button finds a song's tempo and key and remembers them; they also show in Get Info.
  Its panel speeds the song up or slows it down, as on a tape, to a target pitch (up to 12 semitones either way) or a
  target tempo, typed or stepped, for the current song. Speed → Target Pitch offers the same pitches.
- New: the export button is always there, with a clearer icon: without a segment it saves the whole file, audio at its
  current speed.
- New: video segments are cut exactly at the brackets by encoding them again, in near-source quality, and every video
  format can be cut. Settings → Playback → Segments turns it off: the original quality, from the nearest earlier keyframe.
- New: a click on a video plays or pauses it; a double-click still goes full screen.
- New: the video timeline can show the waveform of its sound (Settings → Appearance → Decor → Video player).
- New: View → Show Status Bar.
- Changed: the default accent is lavender again.
- Changed: headers, footers and the players' control rows line up across the window; the duration badge sits at the
  bottom right of a tile.
- Changed: a song's title and artist show at once in the preview pane and Quick Preview, without the cover jumping.
- Changed: speeding up with Keep Pitch keeps beats steadier.
- Changed: a looping video whose controls hid keeps them hidden.
- Fixed: a saved video segment could lose frames after its first keyframe, so its picture smeared until the next one.
- Fixed: the flag stars in the context menu had lost their colors.
- Fixed: dropping files between two tiles of an album put them at its end.
- Fixed: dragging files onto a sidebar folder made the row's text jump.

## 0.5.3 — 2026-11-02

- Changed: a new app icon: a white picture frame with mountains and a sun on dark glass, with blue and red light at the corners.

## 0.5.2 — 2026-11-02

- Changed: a new app icon: a glowing sound wave on a dark tile in the colors of the app.

## 0.5.1 — 2026-11-02

- Changed: in the audio player the top bar is more transparent and hides when the pointer rests, as in the other
  viewers; moving the pointer brings it back.

## 0.5.0 — 2026-11-02

The first public version, free software under the GNU GPL 3.0.

- New: jGlancer looks for a newer version on GitHub once a day and offers it: its notes, Update, Later, Skip This
  Version. An update starts only after its signature has been checked. Settings → General turns this off and has
  Check Now.
- New: About links to the author's GitHub and to the source code, and names the licence.

## 0.4.12 — 2026-11-01

- New: a Black theme (Settings → Appearance → Theme): black background, panels, title bar, mini player and menus,
  fainter lines; dark gray only for buttons, fields and hovered rows. The Dark theme stays as it was.
- Changed: the title bars of the installer, Settings and dialogs match the theme (Windows 11).
- Changed: the accent is exactly the color chosen, in every theme: the default is the icon's blue `#1F3BFF` on switches,
  selection edges and progress bars. Text and thin glyphs in the accent stay a lighter shade of it where needed, so
  they can be read.
- Changed: every ruler with ticks (seeking in video, volume, thumbnail size) is a plain rounded slider. The setting for
  ticks on the ruler is gone. The audio waveform stays.
- Changed: new solid, sharp icons for the Video, Photo and Audio filters, the player's controls and the Settings sections.
- Changed: the filters are quiet: no filled blocks and capitals, the chosen ones slightly raised.
- Changed: the mini player has the blurred cover behind it, as the big player (Settings → Appearance → Effects).
- Changed: smaller big headings, the same corners on buttons and rows, no glow on the playhead.
- Changed: the audio player's scrubber has two looks: Waveform (the narrow one) and Timeline; the wide waveform is gone.
- Fixed: switching videos no longer holds up the window while the last one closes.
- Fixed: a click on the folder in the mini player also scrolls to the file and selects it.
- Fixed: exported segments' temporary files are removed when the player closes.
- Fixed: after an update, shortcuts kept showing the old icon until Windows refreshed it.

## 0.4.11 — 2026-11-01

- New: the app icon, a white eye with a sound wave in its pupil on blue.
- Changed: the accent color is now the blue of the icon.
- New: Settings → Appearance → Accent Color: nine ready colors, a hex field and Windows' color dialog. It applies at
  once in every window; a color too light or too dark for a theme is adjusted there so text stays readable.
- Fixed: switches in the light theme showed Windows' accent color instead of the app's.

## 0.4.10 — 2026-10-20

- New: Settings → Library → Stem Splitting chooses the model: Compact (91 / 60 MB, the default) or Full (the original
  weights, 174 / 115 MB). They sound the same; Full is there for those who want the original. Each downloaded model
  is listed with its size and Remove.

## 0.4.9 — 2026-10-20

- Fixed: another crash while moving files (songs) with a preview open; pictures and covers that are gone no longer
  take the app down anywhere.

## 0.4.8 — 2026-10-20

- Fixed: the app could crash when the selection changed quickly with Quick Preview or the preview pane showing a
  photo (for example while moving several files).

## 0.4.7 — 2026-10-20

- Changed: Quick Preview stays on top of all windows.

## 0.4.6 — 2026-10-20

- New: Quick Preview has Open in Viewer (↗): the file opens in the full viewer.
- New: drag files from Explorer onto the window to open them (a folder dropped on the library still adds it).
- Fixed: after a stack was unfolded, the preview kept its frame timeline.

## 0.4.5 — 2026-10-20

- New: videos with several audio tracks get an Audio Tracks button: pick one, or play several together (Play
  Together, or All Tracks).
- New: subtitles — those in the video and subtitle files named like it beside it (.srt, .ass…); the file's default
  shows by itself, the Subtitles button picks another or turns them off.

## 0.4.4 — 2026-10-20

- Changed: the HDR button shows only for HDR video (HDR10 or HLG); other videos always play the usual way.

## 0.4.3 — 2026-10-20

- New: HDR in the video player — the HDR button (remembered) shows HDR10 and HLG videos at their own brightness on
  an HDR display (turn on "Use HDR" in Windows' display settings). The top bar and the controls then sit above and
  below the picture instead of over it, and the filmstrip hides; off, everything is as before.

## 0.4.2 — 2026-10-20

- New: an image sequence's badge has an arrow — › unfolds the frames, ‹ folds them back.
- New: a folded image sequence in the preview pane and Quick Preview has a timeline: drag through its frames like a
  video, or press play (24 frames a second); "12 / 90" shows the frame.

## 0.4.1 — 2026-10-20

- Fixed: the stem models could not be downloaded (they were in a private repository); they now come from the public
  github.com/volodya88i/jGlancer-models.

## 0.4.0 — 2026-10-20

- New: Split into Stems — a song's menu splits it into vocals, drums, bass and the rest (or 6 stems: also guitar and
  piano) as separate 24-bit WAV files, in a new "<song> split" folder next to it or a folder you choose. It runs on
  this computer with the Demucs model (on the graphics card when it can: a 3-minute song in about 15 seconds),
  in the background with a progress card and Stop; Ctrl+Z moves the result to the Recycle Bin. The model (91 MB for
  4 stems, 60 MB for 6) is downloaded once, only when you agree; Settings → Library shows it with Remove. Your music
  never leaves the computer.

## 0.3.7 — 2026-10-20

- New: the keyboard's media keys (play/pause, next, previous) drive the open video or audio player, else the mini
  player, wherever the focus is. jGlancer takes them only while one of these plays something, so other players
  keep them otherwise.

## 0.3.6 — 2026-10-20

- New: Alt-click "‹ Library" in the audio player and the song goes on in the mini player from the same moment, with
  the player's songs as its queue; "Play in Mini Player" in the player's menu does the same.
- Changed: play, pause, previous and next are solid, sharp glyphs (as on the Mac) in the players, the mini player
  and Quick Preview.

## 0.3.5 — 2026-10-19

- New: image sequences — five or more numbered frames of one name in a folder (render_001.png … render_090.png)
  fold into one stack in the grid, with the frame count on a badge; a click on the badge or a double-click unfolds
  the frames out of the stack (and folds them back). Actions on a folded stack apply to all its frames. Camera
  names such as IMG_ or DSC_ are left alone. Settings → Library → Image Sequences turns it off.
- New: the audio waveform flows into each new song's shape as a wave running left to right, instead of jumping in
  when it has been read; the previous song's settles into a line meanwhile (off with Reduce motion).
- Changed: the narrow waveform is the default.

## 0.3.4 — 2026-10-19

- Fixed: jGlancer did not appear in Windows' Default apps (its capabilities were registered one level too deep),
  so "Make Default…" could not work; registering again moves them to the right place.
- Fixed: after installing for everyone, the Documents folder opened instead of the Default apps page.

## 0.3.3 — 2026-10-19

- Fixed: a file opened from Explorer while an album it is not in was shown played the album's first song (or
  showed its first photo) instead of the file; it now opens with the files of its own folder.

## 0.3.2 — 2026-10-19

- New: jGlancer as the default app for photos, video or music — Settings → Windows has a button for each kind that
  is not jGlancer's yet, and the installer asks the same three questions. Windows lets no program take file types
  itself: jGlancer offers just the chosen kinds and opens Windows' page, where one press of "Set default" does it.
- Fixed: running the installer of the version already installed offers to reinstall instead of "updating" to it.

## 0.3.1 — 2026-10-19

- Changed: the mouse wheel moves the volume and tile-size rulers finely, like dragging; Shift with the wheel steps
  from tick to tick, like Shift while dragging.

## 0.3.0 — 2026-10-19

- New: installer jGlancer-Setup-<version>.exe in the app's own look: for the current user (no administrator) or for
  everyone (Program Files), Start menu and desktop shortcuts, an entry in Windows Apps & features, updates over an
  older version; the uninstaller removes the program and its Explorer entries and asks before deleting the library.
- Fixed: the first-run screen no longer shows empty bars; check boxes and radio buttons use the app's accent color.
- Fixed: no colored fringes on the player's numbers in the light theme.
- Measured: launch 0.4 s, idle 100 MB; a real 2,600-file folder scrolls smoothly at 3200 × 1200 within 420 MB.

## 0.2.0 — 2026-10-14

- New: find duplicates across the library (Edit ▸ Find Duplicates…): copies in groups, the extra ones go to the
  Recycle Bin (undoable) only after a byte-for-byte check.
- New: compare two photos side by side (Compare in the menu, Ctrl+Alt+C) with linked zoom and pan (L), swap (X).
- New: pinned folders — any folder can be pinned to the top of the sidebar (folder menu ▸ Pin to Sidebar).
- New: save the video frame — P saves it as a PNG next to the video, Shift+P copies it; camera button in the player.
- New: Help ▸ About jGlancer with the version and the third-party licences (shipped in the Licenses folder).
- Faster: the first photo shows at once (the grid's thumbnail until the photo is decoded); photos decode straight
  into the picture's memory; background metadata reading waits while the viewer decodes.

## 0.1.0 — 2026-10-14

The first version.

- Library: folders with their trees, a virtualized grid of thumbnails (photos, video, audio covers), kind filters,
  sort, tile size, names, include subfolders, flags in seven colors, search, albums, split view with two panes.
- Preview pane and Quick Preview (Space) with the mini player; Get Info with extended details.
- Photo viewer (zoom, pan, swipe, filmstrip, rotate), video and audio players (speed, frame steps, segment
  selection and export, waveform, zoom and swipe for video), a mini player at the bottom of the window.
- File operations with undo: move, copy, rename, batch rename, Recycle Bin; Open With and Edit In.
- Settings: appearance presets (Performance, Beauty), themes, playback, shortcuts, Explorer integration.
- Explorer: Open With entries, Quick Preview from Explorer and with Space, viewer-alone launch, one app instance.
- Adding big folders in the background with a progress card; a whole drive asks first.
