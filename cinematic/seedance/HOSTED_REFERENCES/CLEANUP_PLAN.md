# Cleanup of the temporary reference hosting. EXECUTED 22 Nov 2026 (owner-authorised): see docs/STORAGE_CLEANUP_2026-11-22.md

**When.** Only after **all eight** films (Ochrebound_Cinematic_01.mp4 to Ochrebound_Cinematic_08.mp4) meet these
conditions, and the owner says go:
- generated and downloaded;
- archived (Drive) and checked for integrity;
- assembled into the final cinematic and integrated in Unity;
- with no generation or reference fetch still pending.

The project now holds 13 PNGs: the 11 originals plus F07_Start_HillPath_Ishia.png and F08_Start_PillarStair.png.


1. **Check nothing still needs the URLs.** No pending generation should reference
   `<retired-preview-host>/`.
2. **Delete only the temporary project.** Use the same wrangler as the deploy, and the exact name:
   `npx wrangler@4.166.0 pages project delete <retired-preview-project>`
   (Confirm the prompt shows `<retired-preview-project>` before answering yes.)
3. **Verify.** `npx wrangler@4.166.0 pages project list` should still show lampstill, ibrahim-sultan and jhanki,
   untouched, and no `<retired-preview-project>`. A GET of any of its URLs should no longer return the image.
4. **Keep the local sources.** The originals stay in `this historical cinematic reference folder/refs` and `this historical cinematic reference folder/plates`, and the
   deploy folder `this historical cinematic reference folder/pages_refs` can be redeployed if ever needed. Mark the manifests in this folder as
   no longer live.

**Catbox (the earlier upload).** The 11 files were uploaded anonymously (no userhash). Catbox only deletes files that
belong to an account's userhash, so they cannot be removed through its API. Nothing references them any more.
