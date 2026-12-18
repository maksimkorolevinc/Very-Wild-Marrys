using System;
using System.Collections.Generic;

namespace NavigationPractice
{
    // Cell centers and movement edges exported from the Store NavMesh.
    public sealed class GridMap
    {
        public const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUV";
        public const int WalkableFlag = 16;
        private readonly byte[] cells;

        public int Width { get; }
        public int Height { get; }
        public int CellCount => cells.Length;
        public int Entrance { get; }
        public int Checkout { get; }

        public GridMap(string text)
        {
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string[] header = lines[0].Split(',');
            Width = int.Parse(header[0]);
            Height = int.Parse(header[1]);
            Entrance = int.Parse(header[2]);
            Checkout = int.Parse(header[3]);
            if (Width <= 0 || Height <= 0 || lines.Length != Height + 1)
                throw new FormatException("Invalid grid dimensions.");

            cells = new byte[checked(Width * Height)];
            for (int y = 0; y < Height; y++)
            {
                if (lines[y + 1].Length != Width)
                    throw new FormatException("Invalid grid row length.");

                for (int x = 0; x < Width; x++)
                {
                    int flags = Alphabet.IndexOf(lines[y + 1][x]);
                    if (flags < 0 || flags is > 0 and < WalkableFlag)
                        throw new FormatException("Invalid grid cell.");

                    cells[y * Width + x] = (byte)flags;
                }
            }

            if (!IsWalkable(Entrance) || !IsWalkable(Checkout))
                throw new FormatException("Entrance and checkout must be walkable.");
        }

        public bool IsWalkable(int cell) => (uint)cell < (uint)cells.Length && (cells[cell] & WalkableFlag) != 0;

        // The exporter records reciprocal edges for adjacent centers on the same floor.
        public bool TryNeighbor(int cell, int direction, out int neighbor)
        {
            neighbor = 0;
            if ((cells[cell] & (1 << direction)) == 0)
                return false;

            neighbor = direction switch
            {
                0 => cell + 1,
                1 => cell - 1,
                2 => cell + Width,
                _ => cell - Width
            };
            return true;
        }

        public int Manhattan(int a, int b) =>
            Math.Abs(a % Width - b % Width) + Math.Abs(a / Width - b / Width);
    }
}

