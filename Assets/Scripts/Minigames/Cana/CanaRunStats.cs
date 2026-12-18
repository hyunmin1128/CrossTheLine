using UnityEngine;

namespace CrossTheLine.Cana
{
    internal sealed class CanaRunStats
    {
        internal static CanaRunStats Current { get; private set; } = new CanaRunStats();
        internal long GoldEarned;
        internal int Servings, Missed, Dashes, Teleports, GameOvers;
        internal double Seconds;
        internal bool PausedForPreview;
        internal bool JudasIntroduced, WaterTutorialShown;

        internal struct MissedGuest
        {
            internal CanaCustomerKind Kind;
            internal int Count;
            internal RuntimeAnimatorController Idle;
            internal Sprite Sprite;
            internal bool FlipX;
        }

        readonly MissedGuest[] misses = new MissedGuest[5];

        internal static void StartAttempt(bool retry)
        {
            if (!retry) Current = new CanaRunStats();
        }

        internal void RecordMiss(CanaCustomer guest)
        {
            Missed++;
            ref var entry = ref misses[(int)guest.Kind];
            entry.Kind = guest.Kind;
            entry.Count++;
            entry.Idle = guest.idleAnimation;
            entry.Sprite = guest.characterSprite.sprite;
            entry.FlipX = guest.characterSprite.flipX;
        }

        internal MissedGuest MostMissed
        {
            get
            {
                var worst = default(MissedGuest);
                foreach (var entry in misses)
                    if (entry.Count > worst.Count)
                        worst = entry;
                return worst;
            }
        }
    }
}
