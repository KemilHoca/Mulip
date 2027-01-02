# Release notes

## 1.1.2 (2 January 2027)

### New: Remember me

- If you tick **Remember me** on the password screen, the account opens without the password even if the app or the computer is closed. It works for encrypted accounts and for unencrypted accounts with a password. The box starts unticked; if you leave it that way, nothing changes.
- Press the lock icon to the left of **Open** in the account list to lock the account; it will ask for the password next time. A warning appears first. You can turn it off with **Don’t show this again** and turn it back on with **Ask before locking the account** in **Settings > Security**. An open lock means that the account currently opens without a password.
- Turn it off in Settings > Security. The password is also asked again after you change the main password, revoke the device or renew the master encryption key.
- Your password is not written anywhere. The key that opens the account is kept in the operating system's secure store; it is not in the account folder or in backups.
- **Note:** While the box is ticked, anyone who uses your session on this computer can open your account. Do not tick it on a shared computer.

### Changes

- The lock button at the bottom left is now a **Sign out** button and does not lock the account. While Mulip stays open, the account opens again from the list without the password. To lock it, press the lock icon in the list; if Mulip is closed after you signed out, the account locks by itself.
- Songs on an artist page can be sorted by date added, title, album, release date, duration or play count.
- When you change the order of a song list, the list returns to the top.
- In the **Add to playlist** menu, playlists that already contain the selected songs are ticked. Adding to such a playlist again shows an "already in the playlist" warning.

### Fixes

- Mulip used more and more memory (RAM) as you moved between pages; closed pages are now removed from memory.
- With crossfade on, the slowly fading last notes of a song could be skipped and the next song started early. Only silence that cannot be heard is skipped now.
- Text from the screen behind was faintly visible before the opening animation ended.

## 1.1.1 (2 January 2027)

### New: Music and videos in encrypted accounts

Encrypted accounts now do everything unencrypted accounts do. Music, videos and Canvas are never written to disk unencrypted.

**Adding and playing**
- Music and videos can be added to an encrypted account, played, skipped through and exported. An exported file is not encrypted.
- On the new account screen, the **Encrypt the account** box is ticked again.
- Music in an unencrypted account is not converted for an encrypted one; import the files again.

**Backup and account tasks**
- A `.mylibrary` backup carries music and videos as well. Old backups still open.
- Merging, moving the account folder, deleting and the integrity check cover music and videos too.
- Renewing the master encryption key encrypts the music again. With a large library this takes long and needs as much free space as the account.

**Good to know**
- Do not delete the original files of the music and videos you add.
- When the first music or video is added to an encrypted account, the account changes to a new format. Mulip 1.0.1 and older versions do not open this account or its backup. The screen says so before you add anything.
- If the password, the backup password and the recovery key are all lost, the music cannot be recovered.
- While the account is open, someone who has taken over the computer can read the music being played. The number of files, their approximate sizes and dates are visible.

### Changes

- Clicking an empty place clears the selection in a list. Clicking buttons, text fields and the player bar does not.
- Songs on an album page can be sorted by title, artist, duration or date added. The album's own order is kept.
- In the full-screen player the pointer hides after 3 seconds without movement and returns when you move the mouse. You can turn this off in Settings > Player.
- Settings > Player has a new **Allow the full-screen player** option. When it is off, the player fills only the Mulip window instead of the whole screen.
- The close button at the top right of the full-screen player is gone; leave with the button at the bottom left, next to the sleep timer. Esc works too.
- **Loudness normalization** starts turned off. If you never changed this setting, it is turned off in your existing account too; you can turn it on in Settings > Player.
- Large images you add are reduced to at most 1200 pixels on the longer side and take less space. Your original file and images added earlier are not touched.
- The app icon is drawn in additional sizes so that it looks sharper on scaled screens.

### Fixes

- The taskbar icon of an installed Mulip did not follow the chosen colour. If you pinned Mulip to the Windows taskbar earlier, a second icon may appear; unpin the old one and pin it again.
- Scrolling with the middle mouse button moved in jerks; it is smoother now.
- Screen readers read a long technical text instead of the song name in song lists; they now read the song and the artist.
- Videos could not be added on Macs without video hardware; the processor now converts them, which takes longer.
- In accounts, Settings opened in the middle of the page; it now opens at the top.
- If the account's disk was removed during a backup, an incomplete backup could look successful. The backup now fails. Unencrypted accounts in 1.0.1 had this problem too.
- Music can no longer be exported into the account's own folder.

## 1.0.1 (24 December 2026)

### Fixes

- On a Mac, Mulip quit while opening the demo or an account; fixed.
- The welcome screen said that every account is encrypted; the text is corrected.

## 1.0.0 (24 December 2026)

### New: Unencrypted accounts

In 0.12.0 every real account was encrypted and could not hold music; music played only in the demo. You can now open an unencrypted account and keep your own music and videos there.

**Creating the account**
- The new account screen has an **Encrypt the account** box. Music cannot be added to encrypted accounts yet, so for now the box starts unticked.
- When you tick it, the screen tells you that songs and videos cannot be added to an encrypted account yet.
- In the account list, an unencrypted account has a folder icon and an **Unencrypted** label.
- A profile picture stands to the left of each account in the list. Encrypted accounts and accounts without a photo show the first letter of the name.

**Music and video**
- Adding, playing and exporting music and videos works in an unencrypted account.
- Music and videos cannot be added to encrypted accounts yet; this is being prepared for the next version.

**Password and security question**
- The password is optional. It is asked only when you open the account in Mulip and does not encrypt the files.
- If you set a password, you also write a security question and its answer. If you forget the password, choose **I forgot my password** and answer the question to set a new password or remove it.
- The password and the answer are not stored as plain text.
- You can add, change or remove the password and the security question later in Settings.

**Backup**
- The account is backed up into a single `.mylibrary-open` file together with its music, videos and covers. The backup has no password, and the screen says so beforehand.
- You can restore the backup on another computer or merge it with another unencrypted account.
- Every file in the backup is checked; a damaged backup is not accepted.
- If a merge is interrupted, the account stays whole, either in its old or its new state.

**Separate from encrypted accounts**
- Encrypted and unencrypted accounts cannot be converted into each other or merged.
- The way encrypted accounts are stored and backed up has not changed.

### New: MP3 and AAC are kept as they are

- MP3 and AAC (M4A) songs you add are no longer converted to FLAC. The sound stays the same and the file does not grow; before, the copy was about four times larger.
- WAV, FLAC, OGG, WMA and other formats are still stored as FLAC.
- Mulip compares the sound of every copy with the source. If it is not exactly the same, that song is stored as FLAC.
- If you export a song stored as MP3 or M4A in the same format, its sound is not compressed again.
- Songs you added before are left alone; both kinds work together in the same library.

### New: Easier importing

- While importing, you can choose the artist, guest artist, album and genre from your library. The list narrows as you type; the arrow in the box opens the whole list. You can also type a new name.
- The same arrow is in the song, artist and video edit forms.
- If you choose a video file, only its sound is added as a song. Your video file does not change. When you choose a folder, the videos in it are skipped.
- You can drop files anywhere on the Import page.
- Common genre names in the files are matched to the built-in genres. For example, "Hip-Hop/Rap" becomes **Hip Hop** instead of opening a separate genre.

### New: Song page

- Clicking a song's title (or right-click > **Song details**) opens the song's own page. You can click the title in lists, on cards, in the history, in the right panel, in the bottom bar and in full screen.
- It shows how many times you have played the song, your total listening time and when you last played it.
- All details such as artist, album, genre, date, length and file format are on the same page.
- You can also play, add to favourites, edit, edit lyrics, add to a playlist or album, export and delete from here.

### New: Getting around

- Every page has previous and next page buttons (‹ ›) at the top left. The side buttons of the mouse and **Alt + Left/Right** do the same.
- Clicking an artist or album name in lists, on cards, in the history and in the player opens its page.
- In the statistics, clicking an artist or album opens its page, clicking a song plays it, and clicking a genre lists its songs.
- Dragging the thin line in the header of a song list makes one of its two neighbouring columns wider and the other narrower. Double-clicking restores the columns. The setting applies to all lists and is kept.
- A playlist shows when each song was added: up to a week like "3 days ago", and as a date after that.

### New: Queue and player

**Queue**
- The playing song stays at the top. A finished song slides out to the left and comes back when you return to the previous song.
- **One click** on a song switches to it.
- The queue is in the **Queue** tab of the right panel; the separate button in the bottom bar is gone.
- **Shuffle again** (while shuffling) and **Rebuild** (with Smart Mix) renew the upcoming songs.

**Player**
- The right panel shows where the song is playing from (for example Favourites or a playlist). Clicking it opens that list at the song's row.
- The cover of the playing song has a moving speaker. Pressing it pauses the song, pressing again continues. The cover of the playing playlist, album and artist has the same speaker.
- Turning off **Settings > Player > Stereo sound** joins the left and right channels, for people listening with one earphone.
- In full screen, the queue button moved to the far left and the favourite button to the left of shuffle; the volume sits midway between repeat and Canvas.
- The lyrics icon is now lines and a note instead of a microphone.

### New: Appearance

**Logo and opening**
- New logo: a play triangle in the middle of three interlocking rings. It follows the accent colour you choose.
- The app icon has no background; the inside of the triangle and the gaps between the rings are transparent.
- A short animation plays when the app opens. A click or a key skips it.

**Colours**
- The **Main Colour Palette** button at the bottom of the welcome screen holds the theme, built-in colours, saved colours and a custom colour. The whole screen changes at once while you pick a custom colour.
- **Save colour** keeps up to 12 custom colours. They are shared by all accounts; right-click one to delete it.
- The colour chosen on the welcome screen is the main colour, and new accounts open with it. In an existing account, **Use the main colour** applies it.

**Window and scrolling**
- On Windows the title bar is gone; pages reach the top of the window. You can drag the window by the empty space at the top.
- Scroll bars are thin with rounded ends and get thicker when you point at them.

**Animations**
- When you change tabs in the right panel, the content slides in from the side of the chosen tab.
- The queue and lyrics panels in full screen open and close smoothly.
- When you add a song to favourites, the heart fills up and small hearts float upwards.
- None of these move when **Reduce motion** is on.

### New: Using the keyboard

- Mulip can now be used with the keyboard alone. All keys are listed in **Help > Keyboard shortcuts**.
- One key is enough in full screen: **← →** seeks, **↑ ↓** changes the volume, **N** and **P** change the song, **F** adds to favorites, **S** shuffles, **R** repeats, **M** mutes, **L** opens the lyrics, **Q** the queue, **C** Canvas and **Z** the sleep timer.
- **Alt+0…9** sets the volume directly: 0 mutes, 9 is full volume, and the rest are evenly spaced.
- On pages **Ctrl+← →** changes the song, **Shift+← →** seeks and **Ctrl+↑ ↓** changes the volume.
- **Alt+↑ ↓** moves between the pages in the left menu, **Ctrl+1…9** opens a page directly, and **F6** moves between the menu, the page, the side panel and the player.
- In a list **F2** edits, **Shift+Enter** plays next, **Ctrl+Enter** adds to the queue and **Shift+F10** opens the right-click menu.

### New: Settings and About

- Section names stand on the right of the **Settings** page. The section you are in is highlighted, and clicking a name takes you there. They are hidden in a narrow window.
- **Settings > Space used** shows how much disk space your songs, videos and images take, and the total.
- An **About** page was added to the menu below Help: the version, the notes of the last two versions, Mulip's licence status and the licences of the components it uses.
- **View more details** on the About page opens this screen, where all changes of a chosen version are listed.
- The right-click menu of the tray icon has a tick for **X minimizes to tray**. Removing it turns the setting off and opens the window.
- The Windows installer uses Mulip's colours and logo, with simpler texts.

### Changed behaviour

- Lists and the queue are reordered with **Ctrl+Shift + arrow** instead of **Alt + arrow**.
- The search box says that searching in lyrics needs at least two words.
- The app always opens with the account list. Leaving an account also opens this list instead of the password screen.
- If you closed the app normally, the last encrypted account opens from the list without asking for its password.
- The **X** button of the window minimizes Mulip to the system tray instead of closing it. A notice appears next to the tray for 2 seconds. You can turn this off in Settings or in the tray menu.
- Notifications appear half transparent just above the player. Information and warnings disappear after 2 seconds; errors stay until you close them.
- **Space** plays and pauses everywhere and does not press the selected button. Buttons are pressed with **Enter**.
- Deleting from the listening history, hiding a Smart Mix suggestion and resetting Smart Mix can be undone with **Ctrl+Z** and redone with **Ctrl+Y**.
- The language chosen on the welcome screen applies to all accounts. A language changed inside an account stays in that account.
- Tips showing the names of buttons open a little later, and the button can be clicked while a tip is open.

### Fixed

**Window and pages**
- A maximized window shrank and grew again while an account or the demo was opening; it now stays as it is.
- Returning to Home took about half a second every time; it now opens at once.
- A maximized window sometimes went past the screen edges when restored.
- The app could fail if it was closed while an account was still loading.
- In a large library, the transition animation of some pages was not visible.
- There was an empty strip at the bottom of pages, above the player.
- On Home, the colour coming from the cover ended in a sharp line, and the scroll bar covered the text of the cards.
- In the light theme some places stayed green instead of the chosen colour.

**Player and queue**
- When reordering the queue with the keyboard, a song moved only once; it now moves on every press.
- The keyboard lost its place in the list after a song was edited or the library was refreshed; it now continues from the same row.
- While a song was playing, animations and the full-screen lyrics stuttered about every 2 seconds.
- Crossfade was not heard when a song ended by itself. It now starts from where the sound really ends.
- When you were at the top of the queue and returned to the previous song, the list stayed further down.
- Rows flickered when you chose a song from the queue, and sometimes jumped back while being dragged.

**Full screen**
- When the window got narrower, the cover shrank first; now the lyrics and queue panels shrink first.
- The lyrics panel was too wide and the queue too narrow; both now have the same width.
- The cover moved up when a notification came, and a grey strip appeared when the pointer reached the top.

**Files**
- Some programs showed the wrong length for a song with a large cover exported as WMA.
- A temporary file sometimes stayed behind after a music or video conversion was cancelled.

### Good to know

- A library changed with this version, and new unencrypted backups, cannot be opened with 0.12.0. Older libraries and backups open in this version.
- Do not open an unencrypted account with 0.12.0. The old version takes it for an encrypted one, asks for a password and can leave the account unusable.
- Do not keep the only copy of important data in Mulip.
- The packages are not signed; Windows and macOS show a warning the first time.
- The macOS version has not been tried on a real Mac.

## 0.12.0 (18 December 2026)

The first installer, made only for trying the app.

### Library

- Adding, editing and deleting songs with confirmation; artist, album, playlist and favourite pages
- Search that ignores Turkish letters (`sarki` finds `Şarkı`) and combined filters
- Multiple selection, bulk editing and sorting by dragging
- 48 built-in genres and your own genres
- Trash; undo and redo for the last 20 actions

### Accounts and backup

- Password-protected encrypted accounts, a recovery key and a demo without a password
- Encrypted `.mylibrary` backup, restore and merging with a preview
- Moving the account folder, renewing the master encryption key and deleting the account

### Music, lyrics and video (only in the demo)

- Importing MP3, WAV, FLAC, M4A, OGG and WMA; continuing an unfinished import
- Queue, shuffle, repeat, full screen, EQ, crossfade, volume levelling and a sleep timer
- Lyrics that can be timed while playing, with TXT and LRC support
- Video playback, a small window, and looping Canvas videos in full screen
- Exporting music as MP3, WAV, FLAC, M4A, OGG or WMA

### Statistics and suggestions

- Listening history, editable charts, goals and a year summary
- Exporting statistics as PDF, PNG, CSV or JSON
- Smart Mix: offline suggestions that state their reason

### Appearance and help

- Dark, light and system theme; accent colour, interface scale, text size and high contrast
- Turkish and English interface
- Offline guide, help tips and error reports
