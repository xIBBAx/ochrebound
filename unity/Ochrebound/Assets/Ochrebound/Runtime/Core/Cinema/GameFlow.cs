namespace Ochrebound.Core.Cinema
{
    public enum FlowStage { Title, Prologue, CharacterSelect, Atelier, Opening, Play }

    /// <summary>
    /// The way into the game: Title, then (on the first run) the illustrated prologue, then Character Select (with the
    /// Atelier open beside it if wanted), then the opening, then play with no load and no cut. Engine-free so the order
    /// is a tested fact, not a convention.
    /// </summary>
    public sealed class GameFlow
    {
        public FlowStage Stage { get; private set; } = FlowStage.Title;

        public bool Begin() => Move(FlowStage.Title, FlowStage.CharacterSelect);
        public bool BeginPrologue() => Move(FlowStage.Title, FlowStage.Prologue);
        public bool PrologueDone() => Move(FlowStage.Prologue, FlowStage.CharacterSelect);
        public bool OpenAtelier() => Move(FlowStage.CharacterSelect, FlowStage.Atelier);
        public bool CloseAtelier() => Move(FlowStage.Atelier, FlowStage.CharacterSelect);
        public bool Choose() => Move(FlowStage.CharacterSelect, FlowStage.Opening);
        public bool OpeningDone() => Move(FlowStage.Opening, FlowStage.Play);

        bool Move(FlowStage from, FlowStage to)
        {
            if (Stage != from) return false;
            Stage = to;
            return true;
        }
    }
}
