using UnityEngine;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// The shape of a tunnel, shared by the builder (which makes the stone) and the Tunnel script (which swaps
    /// walkers between spaces). Everything is in the gate's own frame: +z runs from the outer doorway (z = 0)
    /// into the wall to the inner doorway (z = thickness), x is sideways, and every number is a multiple of 2 m.
    ///
    /// Three spaces share this frame:
    ///  - the entrance nook A: doorway, 8 m straight, a corner, 12 m across, a corner, 8 m to a sealed dead end.
    ///    It is an S shape that looks the same turned half a turn around its middle point M, which is what lets
    ///    a swap be invisible. All of it sits inside the wall's own thickness.
    ///  - the exit nook E: the same S turned half a turn around the middle of the wall, so its doorway opens onto
    ///    the inner side.
    ///  - the hidden corridor H (far below the map): a copy of A that carries on into a long corridor, a hall and
    ///    a passage ending in a copy of E (E').
    /// Walking past M in A swaps you to the matching spot in the hidden corridor (entering on time), or half a turn
    /// around M inside A so you walk back out (entering early). Walking past M' in E' swaps you to M in E.
    /// </summary>
    public static class TunnelLayout
    {
        public const float Width = 4f;
        public const float Height = 4.5f;
        public const float Leg = 8f;             // doorway to the first corner
        public const float Span = 12f;           // across, from corner to corner
        public const float BlockHalfWidth = 16f; // the gate fills the wall this far to each side

        /// <summary>
        /// Bump when the shape changes: the editor then rebuilds the tunnel prefabs once on its own
        /// (TunnelPrefabUpgrade). 2: the hidden route was shortened from about 145 m to about 80 m. 3: the trade spot follows
        /// the stall (it was left at the old hall).
        /// </summary>
        public const int Version = 3;

        public const float HallZ = 40f;          // middle of the hall along z
        public const float HallHalfDepth = 6f;
        public const float HallHeight = 8f;
        public const float CorridorEndZ = 34f;   // the straight corridor ends where the hall begins
        public const float PassageEndZ = 56f;    // the passage ends where the exit nook copy begins
        public const float HiddenMaxZ = PassageEndZ + 22f;

        /// <summary>Where the passage out of the hall runs (times the bend side): close to the corridor, so the hall is a short crossing.</summary>
        public const float PassageX = -4f;

        /// <summary>The hall reaches this far on each side (times the bend side).</summary>
        public const float HallFromX = PassageX - 6f;
        public const float HallToX = 18f;

        /// <summary>The merchant's table, against the hall's far wall halfway along the crossing (x times the bend side).</summary>
        public const float StallX = (Span + PassageX) * 0.5f;
        public const float StallZ = HallZ + HallHalfDepth - 2.4f;

        /// <summary>One open box in the gate frame: x0..x1, z0..z1 and its ceiling height.</summary>
        public struct Box
        {
            public float X0, X1, Z0, Z1, Height;

            public Box(float x0, float x1, float z0, float z1, float height)
            {
                X0 = Mathf.Min(x0, x1);
                X1 = Mathf.Max(x0, x1);
                Z0 = z0;
                Z1 = z1;
                Height = height;
            }

            public Box Moved(float dx, float dz)
            {
                return new Box(X0 + dx, X1 + dx, Z0 + dz, Z1 + dz, Height);
            }

            public Box Turned(float thickness)
            {
                return new Box(-X1, -X0, thickness - Z1, thickness - Z0, Height);
            }
        }

        /// <summary>Where the exit nook copy is moved to inside the hidden corridor.</summary>
        public static Vector2 ExitCopyShift(float side, float thickness)
        {
            // The copy's far leg (at -Span) is moved onto the passage's line.
            return new Vector2((PassageX + Span) * side, PassageEndZ - (thickness - Leg * 2f));
        }

        /// <summary>The entrance nook's boxes.</summary>
        public static Box[] EntranceBoxes(float side)
        {
            float far = Span * side;
            float w = Width * 0.5f;
            return new[]
            {
                new Box(-w, w, 0f, Leg + w, Height),
                new Box(-w, far + side * w, Leg - w, Leg + w, Height),
                new Box(far - w, far + w, Leg - w, Leg * 2f, Height),
            };
        }

        /// <summary>The exit nook's boxes: the entrance turned half a turn about the middle of the wall.</summary>
        public static Box[] ExitBoxes(float side, float thickness)
        {
            Box[] entrance = EntranceBoxes(side);
            Box[] result = new Box[entrance.Length];
            for (int i = 0; i < entrance.Length; i++)
            {
                result[i] = entrance[i].Turned(thickness);
            }

            return result;
        }

        /// <summary>The hidden corridor's boxes, from the entrance copy to the exit copy.</summary>
        public static Box[] HiddenBoxes(float side, float thickness)
        {
            float far = Span * side;
            float w = Width * 0.5f;
            Vector2 shift = ExitCopyShift(side, thickness);
            System.Collections.Generic.List<Box> boxes = new System.Collections.Generic.List<Box>
            {
                new Box(-w, w, 0f, Leg + w, Height),
                new Box(-w, far + side * w, Leg - w, Leg + w, Height),
                // The long corridor, straight on from the second corner.
                new Box(far - w, far + w, Leg - w, CorridorEndZ, Height),
                // The hall: where the merchant will stand.
                new Box(HallFromX * side, HallToX * side, CorridorEndZ, HallZ + HallHalfDepth, HallHeight),
                // The passage to the exit copy.
                new Box(PassageX * side - w, PassageX * side + w, HallZ + HallHalfDepth, PassageEndZ, Height),
            };

            foreach (Box box in ExitBoxes(side, thickness))
            {
                boxes.Add(box.Moved(shift.x, shift.y));
            }

            return boxes.ToArray();
        }

        /// <summary>Middle of the entrance nook's long leg, where the swap happens.</summary>
        public static Vector2 EntranceMiddle(float side)
        {
            return new Vector2(Span * 0.5f * side, Leg);
        }

        /// <summary>Middle of the exit nook's long leg.</summary>
        public static Vector2 ExitMiddle(float side, float thickness)
        {
            return new Vector2(-Span * 0.5f * side, thickness - Leg);
        }

        /// <summary>Middle of the long leg of the exit nook's copy in the hidden corridor.</summary>
        public static Vector2 ExitCopyMiddle(float side, float thickness)
        {
            Vector2 shift = ExitCopyShift(side, thickness);
            return ExitMiddle(side, thickness) + shift;
        }

        /// <summary>The sealed door across the hidden passage, until the far exits open.</summary>
        public static Vector3 InnerDoorSpot(float side)
        {
            return new Vector3(PassageX * side, Height * 0.5f, (HallZ + HallHalfDepth + PassageEndZ) * 0.5f);
        }
    }
}
