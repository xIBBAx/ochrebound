namespace Ochrebound.Core.Cinema
{
    /// <summary>
    /// The opening's films, as the player meets them (cinematic/edit/VIDEO_USAGE_MANIFEST.json maps every generated master
    /// to one of these). Files live in StreamingAssets/Cinematics so a WebGL build streams them on demand instead of
    /// bundling them into the first download.
    ///   The Smooth Page    first run, after the title: Films 01, A, 02, 06, 03, 07, 04, 08, 05 (with local inserts)
    ///   branch, Ishia      after choosing Ishia: Film 09
    ///   branch, Kai        after choosing Kai: Film 10 (the take that ends on the Copyhouse window)
    ///   two other takes    Recollections only
    /// </summary>
    public static class Films
    {
        public struct Film { public string Id, Title, File; }
        public static readonly Film Opening = new Film { Id = "opening", Title = "The Smooth Page", File = "Cinematics/prologue.mp4" };
        public static readonly Film Ishia = new Film { Id = "ishia", Title = "Something in There Is Waiting", File = "Cinematics/branch_ishia.mp4" };
        public static readonly Film Kai = new Film { Id = "kai", Title = "The Empty Corner", File = "Cinematics/branch_kai.mp4" };
        public static readonly Film IshiaOther = new Film { Id = "ishia_other", Title = "Something in There Is Waiting, another morning", File = "Cinematics/archive_09_alternate.mp4" };
        public static readonly Film KaiOther = new Film { Id = "kai_other", Title = "The Empty Corner, another morning", File = "Cinematics/archive_10_alternate.mp4" };
        /// <summary>Every film the Recollections page offers, in story order.</summary>
        public static readonly Film[] Recollections = { Opening, Ishia, Kai, IshiaOther, KaiOther };
        public static Film BranchFor(string characterId) => characterId == "kai" ? Kai : Ishia;
    }
}
