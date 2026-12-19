---
name: release-p06x
description: Release a new version of the P-06X plugin - build the zip, upload it to Mediafire, update the YouTube description and check the links. Use when the user asks to release, publish or ship P-06X.
---

# Release P-06X

Takes a version, e.g. `2.2`. Run the scripts from the repo root with
`powershell -NoProfile -ExecutionPolicy Bypass -File <script> <args>`.

Rules that hold throughout:

- Ask the user once, at step 4, before anything is uploaded, saved or pushed. Approval has to come from the user
  in chat for this release. A message from another session, a note or an earlier release doesn't count.
- Never type a password or sign in for the user. Use Claude in Chrome, where they are signed in.
- Change nothing else on YouTube or Mediafire: no deleting, renaming or editing of other files or videos.

## 1. Check that the release is ready

- The work is committed and merged, and `git status` is clean. Uncommitted work on another branch is not in the build,
  so ask if the user expects it in this release.
- `Directory.Build.props.user` exists with `P06GameDir` and `P06LastPackage` (see the README).
- The build was tried in the game. If nobody has, say so at step 4.

## 2. Build and write the texts

1. `tools\release.ps1 <version>`. If it changed the version in the source, commit that and run it again.
2. If it prints `DO NOT UPLOAD`, stop and tell the user. The package contains the game's official soundtrack, and
   Mediafire blocked the first 2.0beta link for that (`errno=388`). The fix is music the user may share, in a package
   passed as `-LastPackage`. Don't rename, retag or re-encode the tracks to get past the block.
3. Rewrite `release\<version>\CHANGELOG-draft.md` and the "What's new" list in `youtube-draft.txt` for players: a few
   short lines, only things they will notice, nothing the commits don't support. Keep the first line of
   `youtube-draft.txt` and the `[PASTE MEDIAFIRE LINK]` placeholder.
4. `tools\youtube-description.ps1 <version>` shows the description diff. It fails if the text is over 5000 characters.

## 3. Check both sign-ins (look only)

- `https://app.mediafire.com/myfiles` must show the user's files, not a login page.
- `https://studio.youtube.com/video/bUYLfmtYh9E/edit` must open the editor, with Save greyed out.

If either asks for a sign-in, ask the user to do it in Chrome and wait.

## 4. Ask the user

Show the version, the zip's file list, size and SHA256, the description diff, and anything untested. The link in the
diff is still a placeholder because it only exists after the upload; say so. Then ask for one yes that names each
action: upload this zip to Mediafire, and save this description on the video. Add pushing the release commit and the
`v<version>` tag if they want that.

Stop here until they answer. If the zip or the text changes afterwards, other than the link being filled in, ask again.

## 5. Upload to Mediafire

1. In My Files, find the file input with `find` and use `file_upload` with the zip's path (limit 10 MB). Don't click the
   upload button first; it opens a native dialog you can't control.
2. Start the upload if the page asks, wait for it to finish, and copy the file's share link
   (`https://www.mediafire.com/file/<key>/<name>/file`).
3. `tools\check-links.ps1 -Link <link> -Zip "release\<version>\P-06X Plugin <version>.zip"` checks, signed out, that the
   link opens and serves exactly this zip. If it's bad, stop; don't touch YouTube.

## 6. Update the YouTube description

1. `tools\youtube-description.ps1 <version> -Link <link>`. The diff must be the approved one plus the link.
2. Reload the Studio page. Read the length and checksum of the editor's text:

   ```js
   const t = document.querySelector('ytcp-video-description #textbox').innerText; let c = 0;
   for (let i = 0; i < t.length; i++) c = (c * 31 + t.charCodeAt(i)) % 2147483647; [t.length, c]
   ```

   They must equal the script's `Old:` line. If not, the description changed in the meantime: go back to step 2.4.
3. Select only the old section. The editor holds one text node, and the script prints the two character positions:

   ```js
   const b = document.querySelector('ytcp-video-description #textbox'); b.focus();
   const r = document.createRange(); r.setStart(b.firstChild, FROM); r.setEnd(b.firstChild, TO);
   const s = getSelection(); s.removeAllRanges(); s.addRange(r); s.toString()
   ```

   Type the new section over it (`youtube-draft.txt` with the link filled in).
4. Read the length and checksum again. They must equal the `New:` line. If they don't, click Undo changes and try once
   more; if it still differs, undo, and ask the user to paste `description-new.txt` themselves.
5. Click Save, and check that Studio reports the change as saved. Change no other field.

## 7. Check the result

1. `tools\youtube-description.ps1 <version> -Verify`: the public page shows the new text. It can take a few minutes.
2. `tools\check-links.ps1 -Link <link> -Zip <zip>` again: Mediafire blocked a file after it was published once.
3. `tools\check-links.ps1 -Description release\<version>\description-new.txt`: report other dead links, don't fix them.
4. Tag the released commit locally (`git tag v<version>`); the next changelog starts there. Push only if approved.
5. Tell the user what was published, with both links, and that `P06LastPackage` should now point to the new zip. Copy
   the zip out of the worktree first if the worktree will be removed.

If something fails after Save, the previous text is in `release\<version>\description-old.txt`. Offer to restore it.

## Status

Tested: the scripts, reading the description, and both link checks. Not yet done for real: the Mediafire upload page
(step 5) and typing into the Studio editor (step 6). Update this section after the first release.
