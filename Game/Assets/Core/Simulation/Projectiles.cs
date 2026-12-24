using OPFighter.Core.Data;

namespace OPFighter.Core.Simulation
{
    /// <summary>Spawning, moving, clashing and hitting with projectiles (entities).</summary>
    public static class Projectiles
    {
        /// <summary>How far past the wall a projectile flies before it's removed, in pixels.</summary>
        public const int OffstageMarginPx = 64;

        /// <summary>Spawns the projectile of the fighter's current move if this is its spawn frame.</summary>
        public static void Spawn(MatchState st, int owner, in FighterState f, CharacterData d)
        {
            if (!StateIds.IsMove(f.StateId)) return;
            int index = StateIds.MoveIndex(f.StateId);
            var p = d.Moves[index].Projectile;
            if (p == null || f.StateFrame + 1 != p.SpawnFrame) return;
            for (int i = 0; i < Entity.Max; i++)
            {
                if (st.Entities[i].Active) continue;
                int dir = f.FacingRight ? 1 : -1;
                st.Entities[i] = new Entity
                {
                    Active = true,
                    Owner = owner,
                    MoveIndex = index,
                    PosX = f.PosX + dir * GameConstants.PixelsToSubpixels(p.X),
                    PosY = f.PosY + GameConstants.PixelsToSubpixels(p.Y),
                    VelX = dir * p.Speed,
                    FacingRight = f.FacingRight,
                    Life = p.Life,
                    HitsLeft = p.HitCount,
                    Flags = f.Flags & (FighterState.FlagEx | FighterState.FlagSimplified),
                };
                return;
            }
        }

        /// <summary>Moves every projectile one frame and removes spent or offstage ones.</summary>
        public static void Advance(MatchState st)
        {
            int limit = GameConstants.PixelsToSubpixels(GameConstants.StageHalfWidthPx + OffstageMarginPx);
            for (int i = 0; i < Entity.Max; i++)
            {
                ref var e = ref st.Entities[i];
                if (!e.Active) continue;
                if (e.Cooldown > 0) e.Cooldown--;
                e.PosX += e.VelX;
                e.Life--;
                if (e.Life <= 0 || e.PosX > limit || e.PosX < -limit) e.Active = false;
            }
        }

        /// <summary>Opposing projectiles that touch each lose a hit; one with no hits left is gone.</summary>
        public static void Clash(MatchState st, CharacterData d1, CharacterData d2)
        {
            for (int i = 0; i < Entity.Max; i++)
                for (int k = i + 1; k < Entity.Max; k++)
                {
                    ref var a = ref st.Entities[i];
                    ref var b = ref st.Entities[k];
                    if (!a.Active || !b.Active || a.Owner == b.Owner || a.Cooldown > 0 || b.Cooldown > 0) continue;
                    var pa = Data(a, d1, d2);
                    var pb = Data(b, d1, d2);
                    if (!Box.Overlap(pa.Box, a.PosX, a.PosY, a.FacingRight, pb.Box, b.PosX, b.PosY, b.FacingRight)) continue;
                    Spend(ref a, pa);
                    Spend(ref b, pb);
                }
        }

        private static readonly Box[] Scratch = new Box[16];

        /// <summary>Index of an entity owned by the attacker that touches the defender this frame, or -1.</summary>
        public static int Detect(MatchState st, int owner, in FighterState def, CharacterData dd, CharacterData d1, CharacterData d2)
        {
            if (Combat.JuggleSpent(def, dd)) return -1;
            int n = Combat.Hurtboxes(def, dd, Scratch);
            if (n == 0) return -1;
            for (int i = 0; i < Entity.Max; i++)
            {
                var e = st.Entities[i];
                if (!e.Active || e.Owner != owner || e.Cooldown > 0) continue;
                var p = Data(e, d1, d2);
                for (int k = 0; k < n; k++)
                    if (Box.Overlap(p.Box, e.PosX, e.PosY, e.FacingRight, Scratch[k], def.PosX, def.PosY, def.FacingRight))
                        return i;
            }
            return -1;
        }

        /// <summary>Applies entity i's hit to the defender. Returns the freeze it causes.</summary>
        public static int Apply(MatchState st, int i, ref FighterState owner, CharacterData ownerData,
                                ref FighterState def, CharacterData dd, int defenderDir)
        {
            ref var e = ref st.Entities[i];
            var move = ownerData.Moves[e.MoveIndex];
            var p = move.Projectile;
            int away = e.VelX >= 0 ? 1 : -1;
            int freeze = Combat.ApplyHit(p.Hit, move.Type, e.Flags, ref owner, ref def, dd, defenderDir, away, true);
            Spend(ref e, p);
            return freeze;
        }

        public static ProjectileData Data(in Entity e, CharacterData d1, CharacterData d2)
            => (e.Owner == 0 ? d1 : d2).Moves[e.MoveIndex].Projectile;

        private static void Spend(ref Entity e, ProjectileData p)
        {
            e.HitsLeft--;
            e.Cooldown = p.HitInterval;
            if (e.HitsLeft <= 0) e.Active = false;
        }
    }
}
