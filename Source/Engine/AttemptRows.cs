using System;
using System.Collections.Generic;
using System.Linq;

namespace Celeste.Mod.SpeedrunSheet;

/// The rows above the timer: the segments closed with a time since the
/// attempt started, oldest first, each with its serial. A frame adds the most
/// specific segment of each time that closed, shortest first, then its most
/// specific chapter run. A load or a level from the loader
/// empties it, except a re-entry and a death that zeroes the clock with a
/// chapter row kept. A finished run's rows stay up until the next record
/// (keptSerial). The HUD's tier rows show the last and step back from it.
internal sealed class AttemptRows {
    private readonly List<(SegmentRecord Record, int Serial)> rows = [];

    // the last serial of a finished run's rows (a re-entry from the map that
    // carried nothing on or closed a chapter chain at the leave, a Return to
    // Map split closed without a pick): they go when the next run closes its
    // first
    private int keptSerial;

    public IReadOnlyList<(SegmentRecord Record, int Serial)> Rows => rows;

    /// The room the rows show in until the player leaves it: where the last
    /// one closed, or where a re-entry that kept them landed.
    public string LatestRoom { get; private set; }

    /// Counts every record added, so a reader tells a new one from the same one.
    public int LatestSerial { get; private set; }

    public void Clear() => rows.Clear();

    /// Records closed in room. berriesOf is the room map's, for Specificity.
    public void Add(List<SegmentRecord> records, string room, Func<SegmentRule, IReadOnlyCollection<string>> berriesOf) {
        LatestRoom = room;
        rows.RemoveAll(entry => entry.Serial <= keptSerial);
        // one row per time (the most specific of the segments closing with it),
        // shortest first so the widest is on top
        foreach (IGrouping<long, SegmentRecord> sameTime in records.Where(record => !record.Rule.ChapterRun)
                     .GroupBy(record => record.Ticks).OrderBy(group => group.Key)) {
            AddMostSpecific(sameTime.ToList(), false, berriesOf);
        }

        // a chapter run closes with a segment: after it, so the rows show the
        // chapter run and step back to the segment
        AddMostSpecific(records, true, berriesOf);
    }

    private void AddMostSpecific(List<SegmentRecord> records, bool chapterRun,
        Func<SegmentRule, IReadOnlyCollection<string>> berriesOf) {
        if (Specificity.MostSpecific(records.ConvertAll(record => record.Rule), chapterRun, berriesOf) is >= 0 and int shown) {
            rows.Add((records[shown], ++LatestSerial));
        }
    }

    /// A re-entry carried on from a leave whose last record had leftSerial,
    /// landing in room. A run that carries on keeps every row it closed. A
    /// finished one leaves its rows up until the next row closes: what closed
    /// at the leave, or all of a chapter run in pieces that closed there,
    /// whatever twin of it still carries on.
    public void Reentered(bool carried, int leftSerial, bool saveAndQuit, string room) {
        bool chainClosed = rows.Exists(entry => entry.Serial > leftSerial && entry.Record.Rule.SpansLeaves);
        if (!carried || chainClosed) {
            if (!chainClosed) {
                rows.RemoveAll(entry => entry.Serial <= leftSerial);
            }

            keptSerial = LatestSerial;
        }

        if (!saveAndQuit) {
            // shown in this room now
            LatestRoom = room;
        }
    }

    /// The run is over with no level left (a Return to Map split closed
    /// without a pick): what closed keeps its rows until the next row closes.
    public void KeepUntilNextRow() => keptSerial = LatestSerial;
}
