Template. Leave out what doesn't apply, and replace every placeholder with facts you verified.

```markdown
**Dark theme**

![Dark theme](./out/<name>-standard-dark.mp4)

**Light theme**

![Light theme](./out/<name>-standard.mp4)

<version> first, then the fix: <the steps in one line>.

## Problem

<What the user sees, then the cause in the code.>

## Repro steps

<Minimal markup, as in the video.>

1. <step>

**Expected:** <…>
**Actual:** <…>

Verified on Radzen.Blazor <version> <(and master)>.

## Fix

<The behavior first, then the approach. What deliberately stays unchanged.>

## Tests

`<TestClass>` (new):

- <case → what it asserts>

<n> tests fail without the fix. The full `Radzen.Blazor.Tests` suite passes (<count>).
```

With a single theme, drop the headings and use one video. `Fixes #<issue>` goes under Problem. For a feature, Problem
becomes Motivation, and Repro steps becomes Usage.
