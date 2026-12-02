// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Plays the GIF's matching texture atlas only while the dashboard has real work in progress.</summary>
    internal sealed class ForgeActivityAnimation
    {
        internal const int Columns = 6;
        internal const int Rows = 4;
        internal const int FrameCount = Columns * Rows;
        internal const double FramesPerSecond = 12;
        private double _startedAt;
        internal bool IsWorking { get; private set; }
        internal int Frame { get; private set; }

        /// <summary>Samples the clock to update working state and the current animation frame.</summary>
        /// <param name="working">Whether the activity is working.</param>
        /// <param name="now">The current Editor clock sample.</param>
        /// <returns>Whether the working state or frame changed.</returns>
        internal bool Advance(bool working, double now)
        {
            bool changed = working != IsWorking;
            if (working && !IsWorking) _startedAt = now;
            IsWorking = working;
            int frame = working ? (int)(Math.Max(0, now - _startedAt) * FramesPerSecond) % FrameCount : 0;
            changed |= frame != Frame;
            Frame = frame;
            return changed;
        }

        /// <summary>Returns the activity animation to its inactive first frame.</summary>
        internal void Reset()
        {
            IsWorking = false;
            Frame = 0;
            _startedAt = 0;
        }

        /// <summary>Maps an animation frame to its texture coordinates in the furnace atlas.</summary>
        /// <param name="frame">The zero-based frame index.</param>
        /// <returns>The UV rectangle for that frame.</returns>
        internal static Rect FrameUv(int frame)
        {
            if (frame < 0 || frame >= FrameCount) throw new ArgumentOutOfRangeException(nameof(frame));
            // Exported rows run top to bottom; Unity texture coordinates start at bottom left.
            return new Rect((frame % Columns) / (float)Columns, 1f - (frame / Columns + 1) / (float)Rows,
                1f / Columns, 1f / Rows);
        }
    }
}
