---
name: radzen-pr
description: >-
  Prepares a Radzen.Blazor pull request from a fork: records a branded before/after video of the change (released
  package vs. the branch, dark and light theme, cursor, captions, zooms), writes the body and opens the PR. Use when asked to create a PR for Radzen.Blazor, or to record a demo or repro video of a
  Radzen component.
---

# Radzen pull request with video

`<skill>` is this folder. Inspired by Aspire's create-video skill: one look for every video, no narration.

The commands are Bash (Git Bash on Windows). Each block sets nothing for the next: define `W` again in a new shell.

Asked only for a video: do steps 1 to 4. Asked for a PR: do all of them. A change with nothing to see (docs, build,
pure performance) gets no video; use benchmark numbers for performance.

## Prerequisites

Node 22+, ffmpeg with libx264, .NET SDK 11 (Radzen.Blazor compiles its themes only for net11.0). For the PR, `gh`.
If one is missing, say so rather than working around it.

## 1. Workspace, outside the repository

```bash
W="<scratchpad>/<name>"   # a new folder
mkdir -p "$W" && cp -r "<skill>/scripts" "$W/tools" && cp -r "<skill>/app" "$W/app-before" && cp "<skill>/examples/storyboard.mjs" "$W/"
npm ci --prefix "$W/tools" && (cd "$W/tools" && npx playwright install chromium)
```

## 2. Repro page: released package and branch

Edit `app-before/Components/Home.razor`: the **smallest** markup that shows the problem, with the state it is about
(bound value, page, number of loads) visible on the page under an id. Keep `<Ready />`. Keep the content near the top
and about 900px wide. Use neutral sample data (fruits), no customer names. The PR's "Repro steps" use the same markup.

Then copy it and build the two, also after every change to the page (stop the apps first). `RestoreConfigFile` keeps private feeds of the user's NuGet config out of the build:

```bash
rm -rf "$W/app-after" && cp -r "$W/app-before" "$W/app-after" && rm -rf "$W/app-after/bin" "$W/app-after/obj"
cd "$W/app-before" && dotnet build -c Release -p:RadzenVersion=<latest release>
cd "$W/app-after" && dotnet build -c Release -p:RadzenProject="<worktree>/Radzen.Blazor/Radzen.Blazor.csproj" -p:RestoreConfigFile="$W/app-after/nuget.config"
```

Run each in the background, from its own folder (`--culture cs-CZ` sets the culture):

```bash
cd "$W/app-before" && dotnet bin/Release/net11.0/Repro.dll --urls http://localhost:5301
cd "$W/app-after" && dotnet bin/Release/net11.0/Repro.dll --urls http://localhost:5302
```

"Before" is the released version. If the problem is on master but not released, build both from source: a detached
worktree of upstream/master in the scratchpad, labelled `master`. Check that the branch contains the fix: an outdated
checkout records "after" without it.

## 3. Storyboard and recording

Write `storyboard.mjs`: format and scene API in `references/storyboard.md`. Rules:

- 8 to 12 seconds per take, the **same steps** in each. A new feature has one take with `label: 'New'` and `tone: 'neutral'`.
- 3 to 5 steps; captions say what happens, at most about 8 words.
- The last step shows the outcome: `s.expect` **first**, then `s.highlight`, held 3 to 4 seconds.
- Every claim on screen has an `s.expect`, in both takes. Never loosen one to get a recording through: if "before"
  doesn't fail as described, the repro or the description is wrong.
- `themes: ['standard-dark', 'standard']` when the change is visual; only `['standard']` for behavior.

```bash
cd "$W" && node tools/video.mjs record storyboard.mjs            # or only some takes: record storyboard.mjs after
node tools/video.mjs render storyboard.mjs
```

A failed take leaves `clips/<take>[-<theme>]/failed.png`.

## 4. Review

Look at `out/*-sheet.jpg` (one frame per second), and at full-size frames of each take's last step:
`ffmpeg -ss <second> -i out/<name>[-<theme>].mp4 -frames:v 1 frame.png`. Check that:

- each caption matches what is shown, and the bottom caption hides nothing that matters;
- the label (version) is right for each take, and the theme is applied fully;
- text is sharp, nothing is cut off, and no private data is visible;
- each file is under 10 MB. Expect about 0.5 MB.

Show the videos to the user before publishing.

## 5. Checks before the PR

- Branch from `upstream/master`, named `fix/<component>-<what>`, `feature/…`, `perf/…` or `docs/…`. One PR per
  component, with all its fixes.
- New tests fail without the fix and pass with it. Run the full `Radzen.Blazor.Tests` suite and note the count.
- Only intended files in `git diff upstream/master --stat`; never the repro app, the videos or other unrelated files.

## 6. Body

Write `$W/pr-body.md` from `references/pr-body.md`, the video first, so reviewers see the change before reading.
Each video reference is alone in its paragraph, so that the uploaded URL shows as a player.

## 7. Open it

Show the user the title, body and videos, and get their approval before pushing, opening or uploading, unless they
already said to go ahead. Attachments are public and can't be deleted.

```bash
git push -u origin <branch>
cd "$W" && gh pr create -R radzenhq/radzen-blazor --base master --head <fork owner>:<branch> --title "<Component>: <what changes>"   --body-file pr-body.md
```

The videos, in this order of preference:

1. **With write access** to radzenhq/radzen-blazor: add `--attach ./out/<file>.mp4` per video. `gh` uploads them and
   replaces the references in the body. From a fork it fails with "attaching files requires write access to the
   repository", and creates nothing.
2. **From a fork, as players**: open the PR with the video lines left out of the body, and give the user the absolute
   paths. They edit the description on GitHub and drop the files at the top.
3. **From a fork, as GIFs**: make them with `node tools/video.mjs gif out/<file>.mp4`. After the user agrees, upload
   GIF and MP4 to a prerelease of their fork (`gh release create repro-videos-<date> --prerelease -R <fork> …`), and
   put the GIF with an MP4 link in the body.

Never leave a local path such as `./out/…` in a published body. For an existing PR, read its body first, keep the
rest of it, and use `gh pr edit <number> -R radzenhq/radzen-blazor --body-file pr-body.md`. Afterwards check it with
`gh pr view <number> -R radzenhq/radzen-blazor --json body`.

## 8. Clean up

Stop the two apps (only those), and remove worktrees you created. Keep the workspace until the PR is merged, so the
video can be redone after review changes; the video must show what is merged.

When a script or this text is wrong, fix it here, and tell the user.
