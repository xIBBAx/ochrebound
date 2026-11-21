using System.Collections.Generic;
using System.Linq;

namespace Ochrebound.Core.Progress
{
    public enum AtelierStatus { Worn, Owned, Affordable, TooDear, NeedsSeal }

    public sealed class AtelierRow
    {
        public Item Item;
        public AtelierStatus Status;
        public string Note;                        // the plain-language reason shown beside the item
    }

    /// <summary>
    /// The Atelier's rows for one character (engine-free, unit-tested): every item for each of their slots, starters
    /// first then by price, each with an honest status. Nothing here can grant anything; buying and wearing go through
    /// the ledger (Rules.Check), so a Proof-Seal item stays locked in Stage 0 however many Inkmarks are held.
    /// </summary>
    public static class AtelierModel
    {
        public static List<AtelierRow> Rows(Catalog c, State s, string character)
        {
            var rows = new List<AtelierRow>();
            foreach (var it in c.Items.Values.Where(i => i.Character == character || i.Character == "any").OrderBy(i => i.Slot).ThenBy(i => i.Price).ThenBy(i => i.Id))
            {
                var r = new AtelierRow { Item = it };
                bool worn = s.Equipped.TryGetValue($"{character}/{it.Slot}", out var eq) && eq == it.Id;
                if (worn) { r.Status = AtelierStatus.Worn; r.Note = "worn"; }
                else if (s.Owned.Contains(it.Id)) { r.Status = AtelierStatus.Owned; r.Note = "yours"; }
                else if (it.RequiresSeals.Any(x => !s.Seals.Contains(x)))
                { r.Status = AtelierStatus.NeedsSeal; r.Note = "needs a Proof-Seal (not in this build)"; }
                else if (s.Inkmarks >= it.Price) { r.Status = AtelierStatus.Affordable; r.Note = $"{it.Price} Inkmarks"; }
                else { r.Status = AtelierStatus.TooDear; r.Note = $"{it.Price} Inkmarks (you have {s.Inkmarks})"; }
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>The ledger events that choosing this row would record (none if it cannot be had yet).</summary>
        public static List<LedgerEvent> Choose(AtelierRow row, string character)
        {
            var ev = new List<LedgerEvent>();
            if (row.Status == AtelierStatus.Affordable) ev.Add(new LedgerEvent(EventKind.ItemPurchased, row.Item.Id));
            if (row.Status == AtelierStatus.Affordable || row.Status == AtelierStatus.Owned)
                ev.Add(new LedgerEvent(EventKind.ItemEquipped, row.Item.Id, character));
            return ev;
        }
    }
}
