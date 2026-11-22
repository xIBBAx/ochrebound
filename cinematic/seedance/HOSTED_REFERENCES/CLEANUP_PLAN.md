# Cleanup of the temporary reference hosting. NOT EXECUTED: waits for the owner's authorisation

**When.** Only after all five films (Ochrebound_Cinematic_01.mp4 to Ochrebound_Cinematic_05.mp4) have been
generated, downloaded and checked, and the owner says go.

1. **Check nothing still needs the URLs.** No pending generation should reference
   `https://ochrebound-seedance-refs.pages.dev/`.
2. **Delete only the temporary project.** Use the same wrangler as the deploy, and the exact name:
   `npx wrangler@4.166.0 pages project delete ochrebound-seedance-refs`
   (Confirm the prompt shows `ochrebound-seedance-refs` before answering yes.)
3. **Verify.** `npx wrangler@4.166.0 pages project list` should still show lampstill, ibrahim-sultan and jhanki,
   untouched, and no `ochrebound-seedance-refs`. A GET of any of its URLs should no longer return the image.
4. **Keep the local sources.** The originals stay in `cinematic/seedance/refs` and `cinematic/seedance/plates`, and the
   deploy folder `cinematic/seedance/pages_refs` can be redeployed if ever needed. Mark the manifests in this folder as
   no longer live.

**Catbox (the earlier upload).** The 11 files were uploaded anonymously (no userhash). Catbox only deletes files that
belong to an account's userhash, so they cannot be removed through its API. Nothing references them any more.
