# Manual checklist

What only a person at the PC can check: that the game takes what the app types, and that the window is pleasant to use. Run it after a change to the input engine or the window, and on the installed app before a release.

Only a person starts these checks. They press real keys, so close anything that stray text and Enter could harm.

## Before you start

- Use a data folder of your own for the run, as `CLAUDE.md` shows, or your own quick chats are the test data.
- In the controller's software, map a button to a key. F13 to F24 are best.
- In Rocket League's chat settings, Match Chat allows at least friends and teammates. The game doesn't use the key you picked for anything else.
- **Activity** in the window says what each press did. The log is in the data folder, under `logs`.

## In Notepad

Turn on **Listen in every app** in the ⋯ menu for these, and turn it off again after them.

| # | Do this | Expect |
|---|---|---|
| N1 | Add a quick chat: press the controller button, then type "GG go!" | The button's key shows up, and the message box gets the focus |
| N2 | In Notepad, press the button | "tGG go!" and a new line. The "t" is the chat key, which the game would use up. |
| N3 | Type a few letters by hand | They come out as usual: no key is stuck |
| N4 | Turn Caps Lock on, press the button, and turn it off | The message has the same upper and lower case |
| N5 | Hold the button for two seconds | The message comes once |

## In the game

Use a private match or free play.

| # | Do this | Expect |
|---|---|---|
| C1 | Press the button | The message posts, and Activity says it was typed |
| C2 | Send a few different messages while driving | No missing or extra letters, right case, and the car doesn't react |
| C3 | Switch to another window in the middle of a long message | No Enter, nothing more typed, and no stuck key. Chat may stay open in the game. |
| C4 | Hold Ctrl in the middle of a long message | Typing stops. Chat closes once Ctrl is up, and the Start menu stays closed. |
| C5 | Repeat C2 and C3 in fullscreen, borderless and windowed mode | The same |
| C6 | On the installed app, started with Windows: repeat C1 and C2 without opening the window | The same |
| C7 | Press several buttons in quick succession | The extra ones are skipped, Activity says so, and no letter reaches the car |
| C8 | Post a message of 250 characters | It posts whole. If the game cuts it, `QuickChat.MaxMessageLength` must match. |
| C9 | At 60 frames per second, post "GG" and "Nooo" while moving the stick | They post exactly |
| C10 | Turn Caps Lock on with the game in front, then press the button | The case is right |
| C11 | Send a message of two or more parts (about 60 characters) while moving the stick | The parts are in order and none is missing |
| C12 | Set a chat to Insert or Home in the game and in the app, then use it | Chat opens |
| C13 | Bring up a Windows administrator prompt during a long message, then go back | No key is stuck, and the next press works |
| C14 | Leave the app in the tray for several minutes, then press the button | It types as fast as before: compare the times in the log |
| C15 | Set Match Chat to friends and teammates only, then send an All message | It shows up in Team chat |

## The window

| # | Do this | Expect |
|---|---|---|
| W1 | Switch Windows between light and dark | The window follows at once |
| W2 | Turn on a Windows contrast theme, then turn it off again | Everything stays readable, you can still see what's selected, and the usual colors come back |
| W3 | Add a quick chat with Ctrl+N, holding N for a second, then edit and delete it, all with the keyboard | N isn't picked as its key, you always see where you are, and Undo can be reached |
| W4 | Do the same with Narrator on | Every button has a name. The key you picked is read out, and so is a problem when it appears. |
| W5 | With a new data folder and the notice accepted, close the window, choose **OK**, and start the app again. Then close it once more. | The first time, it says that it keeps running in the tray. The window comes back, and there is still one tray icon. The second time, it just closes. |
| W6 | Change a message, then choose **Exit** in the tray menu | It asks about the change before it exits |
| W7 | Make the window as small as it goes, with the editor open | Save and Cancel stay in view, and the rest scrolls |
| W8 | Press Win+B, go to the app's icon with the arrow keys, and press Enter. Go there again, press the menu key, then Esc. Open the menu once more and choose **Exit** with the arrow keys and Enter. | Enter opens the window, Esc closes the menu, and the app exits |
| W9 | While the app runs, change **Scale** in Windows' display settings, then change it back | The icons in the tray and in the window's title bar are sharp each time |
| W10 | With a new, empty data folder, start the app with `--tray` | No window opens, and the tray icon's tooltip says "Open to finish setup" |
| W11 | Open the window from there and close it. Start the app again, choose **Continue** without the tick, then tick **I understand** and choose **Continue**. | Closing the window ends the app. After the start, it asks for the tick, and then the notice is gone for good. |
| W12 | With another new data folder, go through the notice with Narrator on | It reads the whole notice, the tick box and both buttons, and says what is missing when you continue without the tick |
| W13 | With no quick chats, choose **Start with a few examples**, then press F1 to F5 in the game, one at a time | Each types what the text under the button says: "Spanish!" goes to Team chat, and the others go to All chat |
| W14 | Export your quick chats, delete one, and import the file with **Add to yours** | Only the deleted one comes back |
| W15 | Import the file again with **Replace yours**, and choose **Export mine first…** | It saves the copy, says so, and asks once more before anything is deleted |
| W16 | While Windows asks for a file, choose **Exit** in the tray menu | The app comes to the front with that dialog and stays open |
| W17 | With the keyboard, go to **Export…** in Settings, hold Enter for a second, then hold Esc for a second | Windows' dialog opens and nothing is saved by itself. Esc closes it and nothing else, and the window can be used as before. |
| W18 | Choose **Import…**, and double-click a file that isn't an export, such as any other `.json` file, right over one of your quick chats | It says what's wrong with the file, and the quick chat behind it doesn't open |
| W19 | Do W14 and W15 with Narrator on | It reads what is in the file, both choices with what they do, and the question before replacing |

## The settings

Accept the first-run notice and add a quick chat with a key first: S8 and S10 need both.

S4 and S5 need a copy that uses its normal data folder. With another one, **Start with Windows** isn't shown. Afterwards, turn the app on again in Task Manager. Then, unless it's the installed app, turn **Start with Windows** off, or Windows goes on starting this build.

| # | Do this | Expect |
|---|---|---|
| S1 | Make a Party quick chat while the Party key is empty, click **Set the key**, and press the key the game uses for Party Chat | Settings opens and waits for the key, then you're back at your message. In the game, it posts in Party Chat. |
| S2 | Change **Wait for chat to open** to 1000, switch to the game without pressing Enter, and press the button | The message comes a second after chat opens. Put it back with **Reset typing**. |
| S3 | Turn **Fast typing** off with the mouse, then send a long message. Then turn it on again. | The message takes a little longer and is complete. The switch's dot stays on the side it went to. |
| S4 | Turn on **Start with Windows**, sign out, and sign in again | The app is in the tray and no window opens |
| S5 | Turn the app off in Task Manager's startup list, then go back to Settings | It says so, and **Open Startup apps** leads to where you can turn it on again. The app doesn't do that itself. After you turn it on there and come back, Ctrl+1 and Ctrl+2 still work. |
| S6 | Choose Light, then Dark, then System, and switch Windows between light and dark each time | The window changes only with System |
| S7 | Open a second program, go back to Settings, open **Game detection**, and choose **Use this window** | The readout names that program, and the header says when it's in front. **Reset game detection** brings the game back. |
| S8 | Turn **Quick chats on** off and on in the tray menu | The icon turns gray and back, and the window's switch follows |
| S9 | Turn **Listen in every app** on and off in Settings, with a double-click too | The card says what it means while it's on, nothing above it moves, and the Party key stays |
| S10 | Look at the tray icon on a light and a dark taskbar with quick chats on, off, and with **Listen in every app** on | You can tell the three apart |
| S11 | Under **Data**, click **Data** and **Log**. Under **About**, click **GitHub**, **License** and **Third-party notices** | Each opens what it says |

## The installed app

Do these with the installer from the draft release, downloaded with a browser, on a PC or a Windows account that doesn't have the app. [docs/releasing](../releasing/README.md) says where this and the next part fit.

| # | Do this | Expect |
|---|---|---|
| I1 | Right-click the installer and look under **Properties → Digital Signatures** | A signature with the publisher's name and a timestamp |
| I2 | Run it | If Windows warns, it names the publisher. Nothing asks for an administrator. The app opens. |
| I3 | Look for the app in the Start menu and in Windows' list of installed apps | It's in both, with its icon |
| I4 | Do C1, C2 and C6 | The same as there |
| I5 | Turn **Start with Windows** on, leave the app open, and uninstall it in Windows' list of installed apps | The app closes. Its folder, its shortcut and its entry in Task Manager's startup list are gone. Your quick chats are there again when you install it once more. |

## An update

These need a published version and an older one, so the first release has none of them. Install the older version first, and again before U3 and U4.

| # | Do this | Expect |
|---|---|---|
| U1 | Start the older version, wait two minutes, and open **Settings → Updates** | It says that the new version is ready. **Restart to update** is there and in the tray menu. |
| U2 | Choose **Restart to update**, with Rocket League open | The new version opens within seconds, with your quick chats. The game isn't affected. |
| U3 | Turn **Start with Windows** on, wait until the update is ready again, and restart the PC | The new version is in the tray, and no window opens |
| U4 | With an update ready, choose **Exit**, and start the app right away | It opens as the new version |
