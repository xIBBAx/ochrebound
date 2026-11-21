mergeInto(LibraryManager.library, {
  // flush Application.persistentDataPath (IDBFS) to IndexedDB after the game writes its save or settings
  OchreSyncFs: function () {
    if (typeof FS !== "undefined" && FS.syncfs) {
      FS.syncfs(false, function (err) { if (err) console.warn("Ochrebound: save sync failed: " + err); });
    }
  }
});
