# Current photo and Settings — 0.4.3

Settings is the sidebar label and window title. The page displays the installed app version. Hardware/runtime details remain available under Technical information, initially collapsed and only loaded when expanded.

The photo being viewed has a blue outline and Viewing badge. Keep remains a separate album-selection decision with its checkbox and gold border. Clicking a thumbnail does not automatically keep it. Clicking its Keep checkbox also makes it the current photo. Moving keyboard focus into a tile using Tab keeps the preview/current state aligned; focusing unrelated fields does not remove the current-photo marker.

Keyboard navigation scrolls the current photo into the gallery viewport and focuses its tile. Returning from the large preview brings its current photo into view. Background gallery scrolling is deferred while the large preview is active. Metadata-only updates do not recenter the gallery, and a card underneath the pointer is not moved by automatic scrolling unless keyboard focus navigation requests it.

Four new headless cases verify mouse clicks, Keep/current independence in light and dark themes, keyboard navigation across rows, return from preview, bounded realization, and Settings naming/lazy technical information. The complete regression suite passed 200 tests. Existing preview, Keep-flicker and sidebar tests remain passing.

This is an actual compiled Avalonia headless render using generated test photographs. No private user image from the reported screenshot was copied into the repository:

![Individual current-photo marker after navigation](images/current-photo-focus.png)

Windows builds and self-contained startup are checked locally. Installer execution is not performed over the registered user installation. ARM64 packages are cross-built only. Native high-DPI/physical-device validation remains pending; Android packages remain at 0.4.0.
