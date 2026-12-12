# One sidebar scroll surface — 0.4.4

The previous sidebar wrapped a separately scrolling, height-limited folder list inside the sidebar scroll viewer. This produced two vertical scrollbars and competing mouse-wheel regions.

The folder list now presents its items directly within the outer sidebar scroll surface. It has no nested scroll viewer or 180-pixel viewport. Navigation, Sources & folders and Categories scroll together. Settings and Help remain fixed at the bottom. The folder list retains selection bindings and virtualizes using the outer effective viewport.

Two new headless integration cases check a 1,000-folder list with one visible vertical scrollbar, fewer than 100 realized folder containers, actual mouse-wheel scrolling over folder rows, access to bottom category controls, and normal folder-based photo filtering. A single-line text box still has an internal template scroll viewer; it is not a second visible sidebar scrollbar.

The screenshot is an actual compiled Avalonia headless render with generated folder names, scrolled to the bottom:

![Shared sidebar scrollbar](images/sidebar-single-scroll.png)

Native high-DPI interaction is not claimed. Windows packages are built locally; execution of the installer is not repeated over the existing user installation. Mobile artifacts remain at the 0.4.0 milestone.
