# Storyboard

An ES module with a default export. Working example: `examples/storyboard.mjs`.

| Field | |
|---|---|
| `name` | File name of the output: `out/<name>[-<theme>].mp4` |
| `title` | Header text, the PR in a few words |
| `themes` | Radzen themes; one video each, passed to the app as `?theme=`. Left out: one video, no parameter |
| `locale` | Browser locale, `en-US` by default. The server culture is the app's `--culture` |
| `ready` | Selector that must exist before recording, `[data-interactive]` by default; `null` for pages without it, such as the demos |
| `takes` | `{ id, url, label, tone, run? }`, joined in order. `tone`: `bad` (red), `good` (green), `neutral` (blue) |
| `run(s, { take, theme })` | The steps, for takes without their own `run` |

## Scene

Targets are CSS selectors (the first match) or Playwright locators. A missing target fails the recording.

| Call | |
|---|---|
| `step(caption, actions, seconds = 2.2)` | Shows the caption, runs the actions, then holds so the step lasts at least `seconds`. Zooms out first |
| `click(target, { button, clickCount, after })`, `hover`, `drag(from, to)`, `scroll(dy)` | With a visible, eased cursor |
| `type(target, text)`, `press(key)` | |
| `expect(target, text, { exact })` | Fails unless the element's text, or an input's value, contains `text` within 5 seconds. `exact: true` compares all of it: use it for numbers and lists |
| `highlight(target, label, { tone, zoom, pad })` | Ring, label and zoom. `zoom: 1` for none |
| `clear()` | Removes highlights, zooms out. Rings don't follow the page: clear before scrolling or changing layout |
| `zoom(target, scale)`, `zoomOut()`, `hold(seconds)` | |
| `page` | The Playwright page, to wait for something: `await s.page.locator(…).waitFor()` |

## Radzen pitfalls

- Closed popups stay in the DOM: scope to the open one, such as `.rz-multiselect-panel:visible li`.
- `id` on a component is its root element; a DropDown's popup is `#popup-<id>` and its filter `#search-<id>`.
- Filters and `LoadData` are debounced: wait for the result (a hidden row, a changed count) before the next click.
- Prefer content the user sees (`hasText`) over the position of a row.
- Popups are outside the component, so a wide highlight of the component doesn't include them.
- Only what repaints is captured. A value that isn't rendered on the page can't be shown: render it.

## Fixed look

1920x1080, 30 fps, H.264. The page is 1280x720 CSS pixels, captured at 2x. Change the look in `scripts/video.mjs` for
every video, never for one.
