# Preview and Keep fixes — 0.4.2

Clicking Keep updates the photograph and counters without rebuilding unchanged gallery rows. Filters and sorts refresh when their membership/order actually changes. Surviving photos within a row retain their controls, bitmap instances and thumbnail widths. Explicit source rescans still invalidate thumbnail caches and reload changed previews. Gallery row containers have no row-wide selection/hover background; the individual photo retains its Keep indicator.

The large preview uses a dark toolbar with Previous, Next, Fit, zoom, Full screen, Keep this photograph and a current-photo counter. The bottom filmstrip follows the visible gallery scope and highlights the current photo. Kept photos have a check badge. Thumbnails are loaded lazily and disposed when recycled; the filmstrip uses horizontal virtualization.

Left/Right navigate one photograph, Home/End jump to the ends, Space toggles Keep, F11 toggles full screen and Escape closes the viewer. Navigation returns keyboard focus to the image without a focus adorner, preventing focus rectangles from wandering onto toolbar controls. Clicking a filmstrip item changes the preview; selection is shared with the gallery and autosaved. In a selection-filtered view, unkeeping the current photo advances to the next remaining photo. Empty views disable Keep/navigation; undo can restore the last photo.

Photo selection goal is only a reference count, such as 100. The app permits more or fewer selections and does not choose photos automatically. Settings and built-in Help explain this directly.

## Executed regression coverage

Seven new Avalonia headless interaction cases verify:

- A real mouse Keep click in Favourites causes no row collection change, tile replacement or thumbnail bitmap replacement.
- Removing a photo from Selected preserves surviving thumbnail controls/bitmaps and advances the preview; empty-view and undo states stay synchronized.
- Actual headless key press/release input navigates exactly once with toolbar buttons, the Keep checkbox or filmstrip focused; Space toggles the current photo once.
- Rating sorts and tag-search membership update without resetting the row collection.
- A 10,000-record filmstrip realizes fewer than 100 tiles and brings the current photo into view.
- A real Next-button mouse click, Keep binding, zoom and Fit work with the licensed photographic regression fixtures.
- An explicit folder rescan reloads modified image bytes in thumbnails and the current preview while preserving review selections.

The complete suite passed 196 tests; the regression report is packaged as TEST_REPORT.html. These tests include actual decoding, bindings, input routing, generated project files and bitmap identity checks. They are not native high-DPI interaction or physical-device tests. No private user photographs were added to fixtures or screenshots.

![Actual compiled preview with licensed photographs](images/preview-photographs.png)

![Actual compiled 10,000-record filmstrip test using synthetic imagery](images/preview-filmstrip.png)

Windows x64 builds/startup are checked locally. Installer execution is not repeated over the existing user installation. Windows ARM64 packages are cross-built; native ARM64 execution is untested. Mobile packages remain at 0.4.0; this is a desktop patch.
