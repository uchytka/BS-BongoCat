using System;
using Zenject;

namespace NoteCutKeypress
{
    /// <summary>
    /// Subscribes to good cuts. The handler only bumps a counter.
    /// </summary>
    internal class NoteCutKeyListener : IInitializable, IDisposable
    {
        private readonly ScoreController _scoreController;
        private BongoTapService _taps;

        public NoteCutKeyListener(ScoreController scoreController)
        {
            _scoreController = scoreController;
        }

        public void Initialize()
        {
            _taps = Plugin.Taps;
            _scoreController.scoringForNoteStartedEvent += OnScoringForNoteStarted;
        }

        public void Dispose()
        {
            _scoreController.scoringForNoteStartedEvent -= OnScoringForNoteStarted;
        }

        private void OnScoringForNoteStarted(ScoringElement scoringElement)
        {
            if (Plugin.ModConfig == null || !Plugin.ModConfig.Enabled || _taps == null)
                return;

            if (!(scoringElement is GoodCutScoringElement cut) || cut.noteData == null)
                return;

            var note = cut.noteData;
            if (note.colorType == ColorType.None)
                return;

            if (note.scoringType == NoteData.ScoringType.Normal
                || (note.scoringType == NoteData.ScoringType.ChainHead && Plugin.ModConfig.IncludeBurstSliderHeads))
            {
                _taps.Bump();
            }
        }
    }
}
