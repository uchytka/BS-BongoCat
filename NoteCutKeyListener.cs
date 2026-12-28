using System;
using Zenject;

namespace NoteCutKeypress
{
    /// <summary>
    /// Hooks ScoreController good-cut events and queues taps for Bongo Cat.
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
            Plugin.Log?.Info(
                $"NoteCutKeyListener ready (pipeConnected={_taps?.PipeConnected == true}).");
        }

        public void Dispose()
        {
            if (_scoreController != null)
                _scoreController.scoringForNoteStartedEvent -= OnScoringForNoteStarted;
        }

        private void OnScoringForNoteStarted(ScoringElement scoringElement)
        {
            var config = Plugin.ModConfig;
            if (config == null || !config.Enabled)
                return;

            if (!(scoringElement is GoodCutScoringElement goodCut))
                return;

            NoteData noteData = goodCut.noteData;
            if (noteData == null)
                return;

            if (noteData.colorType == ColorType.None)
                return;

            if (!ShouldProcess(noteData, config))
                return;

            // One tap per good cut. Service drip-feeds so lobby friends see them
            // (Bongo drops frames with ≥8 taps) and so pipe/keyboard stay clean.
            _taps?.EnqueueTap(1);
        }

        private static bool ShouldProcess(NoteData noteData, PluginConfig config)
        {
            switch (noteData.scoringType)
            {
                case NoteData.ScoringType.Normal:
                    return true;
                case NoteData.ScoringType.ChainHead:
                    return config.IncludeBurstSliderHeads;
                default:
                    return false;
            }
        }
    }
}
