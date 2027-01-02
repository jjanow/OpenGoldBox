# Clear letters (FONT: CLEAR)

The game's words in a smooth, proportional typeface with capitals and small letters, drawn at the window's own resolution. OPTIONS, DISPLAY,
FONT: **CLEAR** (the default), GAME (the game's own 8×8 font) or READABLE (our pixel font in the same cells). The setting is `"Font"` in
`client.json`; an older file's `ReadableFont: true` reads as READABLE.

## How it works

- **Nothing about a screen changes.** Every screen draws its text through `TextFont.Draw` into the 320×200 frame as before; menus,
  hit areas and the cells of a line stay where they are. Beside its pixels, the frame notes each character in `IndexedFrame.Text` (`TextLayer`).
- **Pixels decide what shows.** When the frame goes to the window, a noted cell counts only if its 64 pixels are still exactly what its glyph left
  there. So a box drawn over a text hides it and a page put back brings it back, without a word from the screen. Counted cells are taken out of
  a copy of the picture and drawn as type over it; the others stay pixel glyphs.
- **Colour swaps** of a whole frame go through `IndexedFrame.Remap`, which takes the text along. A swap written straight into the pixels turns that
  text back into pixel glyphs.
- **Type:** Atkinson Hyperlegible Regular (Braille Institute, SIL Open Font License 1.1), rasterised at the exact size (`ClearFont`,
  `ClearTextPainter`), with STRETCH 4:3 too.

## Layout (`ClearLayout`)

- Each text starts at its own cell, and so does each menu word and each column (two spaces or more). Inside a text the letters take
  their own widths. Numbers behind a label and `Chrome.TextRight` keep their right edge.
- A text wider than its cells uses the room before the next one, then is narrowed.
- A text window's printed text (`Chrome.TextRuns`) is wrapped anew to the window's width. The window says which line breaks are its own
  (`TextWindow.Wrapped`) and what is still to be typed (`TextWindow.Rest`), so letters never move or change while a text types out.
- The lit bar of a menu covers whole words (the original's runs to the next word's hotkey, which may stand inside it: daYs).

## Capitals (`TextCase`)

The games write in capitals only. Sentence starts, speech, abbreviations (HP, THAC0), single letters (keys, slots, compass points) and names are told from
the text. Names come from our own list, `src/GoldBox.Core/Explore/ProperNames.txt`, and from the party. A name that is missing shows in small
letters: add it to the list. Small letters a writer already used stand; a path keeps its own case.

## For a new screen

- Draw with `Chrome.Text` / `TextFont.Draw` and the clear letters follow. Draw a line in one call where it is one text, and each thing the mouse can hit
  in a call of its own.
- Numbers: `Chrome.TextRight`. A person's name: `TextCase.Name`. A file's name: `asWritten: true`. Printed prose: a `TextWindow` and
  `Chrome.TextRuns`. Wrap your own text after `TextCase.Apply`, so that a line's start isn't taken for a sentence's.
- Recolour with `IndexedFrame.Remap`.
- Rows kept and put back later go through `IndexedFrame.Keep` and `PutBack` (with the colour map, if any), not through the raw pixels.
- A `TextProse` is made anew for each frame: it counts the cells drawn for it.

## Limits

- The German Dark Queen of Krynn keeps its capitals: German nouns can't be told from the text.
- The automap's tiny labels, runes, and words that are part of a picture stay pixels.
- A word that is a name in one place and ordinary in another gets one spelling.
