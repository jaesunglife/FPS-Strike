using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 적 길찾기와 엄폐 지점. 맵을 1m 격자로 나눠 장애물 칸을 표시하고 A*로 경로를 찾습니다.
    /// 엄폐 지점은 허리 높이 이상의 장애물 바로 옆 칸입니다.
    /// </summary>
    public partial class Game
    {
        const float CELL = 1f;
        int gridN;              // 한 변의 칸 수
        float gridOrigin;       // 격자 (0,0) 칸의 왼쪽 아래 좌표
        bool[] blocked;
        readonly List<Vector2> coverPoints = new List<Vector2>();

        // A* 작업 버퍼
        float[] gScore; int[] cameFrom; int[] openStamp, closedStamp; int stamp;
        readonly List<int> heap = new List<int>();
        float[] fScore;

        void BuildNav()
        {
            gridN = Mathf.CeilToInt(ARENA * 2 / CELL);
            gridOrigin = -ARENA;
            int n = gridN * gridN;
            blocked = new bool[n];
            gScore = new float[n]; fScore = new float[n]; cameFrom = new int[n]; openStamp = new int[n]; closedStamp = new int[n];
            for (int iz = 0; iz < gridN; iz++)
                for (int ix = 0; ix < gridN; ix++)
                {
                    var c = CellCenter(ix, iz);
                    blocked[iz * gridN + ix] = BlockedAt(c.x, c.y, 0.55f);
                }
            // 엄폐 지점: 막히지 않은 칸 중 바로 옆(4방향)에 높이 0.9m 이상인 장애물이 있는 곳
            for (int iz = 1; iz < gridN - 1; iz++)
                for (int ix = 1; ix < gridN - 1; ix++)
                {
                    if (blocked[iz * gridN + ix]) continue;
                    var c = CellCenter(ix, iz);
                    bool near = false;
                    foreach (var b in boxes)
                    {
                        if (b.y1 < 0.9f) continue;
                        if (CircleBox(c.x, c.y, 1.0f, b)) { near = true; break; }
                    }
                    if (near && (ix + iz) % 2 == 0) coverPoints.Add(c);
                }
        }

        Vector2 CellCenter(int ix, int iz) => new Vector2(gridOrigin + (ix + 0.5f) * CELL, gridOrigin + (iz + 0.5f) * CELL);

        int CellOf(float x, float z)
        {
            int ix = Mathf.Clamp(Mathf.FloorToInt((x - gridOrigin) / CELL), 0, gridN - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt((z - gridOrigin) / CELL), 0, gridN - 1);
            return iz * gridN + ix;
        }

        int NearestOpen(int c)
        {
            if (!blocked[c]) return c;
            int cx = c % gridN, cz = c / gridN;
            for (int r = 1; r < 6; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= gridN || z >= gridN) continue;
                        if (!blocked[z * gridN + x]) return z * gridN + x;
                    }
            return c;
        }

        void HeapPush(int c)
        {
            heap.Add(c); int i = heap.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (fScore[heap[p]] <= fScore[heap[i]]) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; }
        }
        int HeapPop()
        {
            int top = heap[0]; int last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            if (heap.Count > 0)
            {
                heap[0] = last; int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < heap.Count && fScore[heap[l]] < fScore[heap[m]]) m = l;
                    if (r < heap.Count && fScore[heap[r]] < fScore[heap[m]]) m = r;
                    if (m == i) break;
                    (heap[m], heap[i]) = (heap[i], heap[m]); i = m;
                }
            }
            return top;
        }

        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        /// <summary>(sx,sz)에서 (tx,tz)까지 경로를 path에 채웁니다(시작점 제외, 끝점 포함). 찾으면 true.</summary>
        bool FindPath(float sx, float sz, float tx, float tz, List<Vector2> path)
        {
            path.Clear();
            int s = NearestOpen(CellOf(sx, sz)), t = NearestOpen(CellOf(tx, tz));
            if (s == t) { path.Add(new Vector2(tx, tz)); return true; }
            stamp++; heap.Clear();
            int tX = t % gridN, tZ = t / gridN;
            gScore[s] = 0; fScore[s] = Heur(s % gridN, s / gridN, tX, tZ); cameFrom[s] = -1; openStamp[s] = stamp; HeapPush(s);
            int iters = 0;
            while (heap.Count > 0 && iters++ < 9000)
            {
                int c = HeapPop();
                if (closedStamp[c] == stamp) continue;
                closedStamp[c] = stamp;
                if (c == t)
                {
                    var cells = new List<int>();
                    for (int k = c; k != -1 && k != s; k = cameFrom[k]) cells.Add(k);
                    cells.Reverse();
                    foreach (var k in cells) path.Add(CellCenter(k % gridN, k / gridN));
                    if (path.Count > 0) path[path.Count - 1] = new Vector2(tx, tz);
                    SmoothPath(sx, sz, path);
                    return true;
                }
                int cx = c % gridN, cz = c / gridN;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + DX[d], nz = cz + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= gridN || nz >= gridN) continue;
                    int ni = nz * gridN + nx;
                    if (blocked[ni] || closedStamp[ni] == stamp) continue;
                    if (d >= 4 && (blocked[cz * gridN + nx] || blocked[nz * gridN + cx])) continue; // 모서리 끼임 방지
                    float g = gScore[c] + (d >= 4 ? 1.414f : 1f);
                    if (openStamp[ni] == stamp && g >= gScore[ni]) continue;
                    openStamp[ni] = stamp; gScore[ni] = g; cameFrom[ni] = c;
                    fScore[ni] = g + Heur(nx, nz, tX, tZ);
                    HeapPush(ni);
                }
            }
            return false;
        }

        static float Heur(int ax, int az, int bx, int bz)
        {
            int dx = Mathf.Abs(ax - bx), dz = Mathf.Abs(az - bz);
            return (dx + dz) + (1.414f - 2) * Mathf.Min(dx, dz);
        }

        /// <summary>바로 갈 수 있는 지점은 건너뛰어 경로를 매끄럽게 합니다.</summary>
        void SmoothPath(float sx, float sz, List<Vector2> path)
        {
            var from = new Vector2(sx, sz);
            int i = 0;
            var outp = new List<Vector2>();
            while (i < path.Count)
            {
                int far = i;
                for (int j = path.Count - 1; j > i; j--) if (WalkLine(from, path[j])) { far = j; break; }
                outp.Add(path[far]);
                from = path[far];
                i = far + 1;
            }
            path.Clear(); path.AddRange(outp);
        }

        /// <summary>두 지점 사이를 반지름 0.5m 원기둥이 막힘 없이 걸어갈 수 있는지.</summary>
        bool WalkLine(Vector2 a, Vector2 b)
        {
            float d = Vector2.Distance(a, b);
            int steps = Mathf.CeilToInt(d / 0.5f);
            for (int k = 1; k <= steps; k++)
            {
                var p = Vector2.Lerp(a, b, k / (float)steps);
                if (blocked[CellOf(p.x, p.y)] && BlockedAt(p.x, p.y, 0.45f)) return false;
            }
            return true;
        }

        /// <summary>플레이어 눈에서 보이지 않는, 적 근처의 엄폐 지점. 없으면 false.</summary>
        bool FindCover(Enemy e, out Vector2 best)
        {
            best = default; float bestScore = float.MaxValue;
            var eye = new Vector3(px, EyeY, pz);
            foreach (var c in coverPoints)
            {
                float de = Vector2.Distance(c, new Vector2(e.x, e.z));
                if (de > 14) continue;
                float dp = Vector2.Distance(c, new Vector2(px, pz));
                if (dp < 6) continue;
                bool taken = false;
                foreach (var o in enemies) if (o != e && o.alive && o.hasCover && Vector2.Distance(o.cover, c) < 1.5f) { taken = true; break; }
                if (taken) continue;
                if (ClearLine(eye, new Vector3(c.x, 1.0f, c.y))) continue; // 플레이어에게 보이면 엄폐가 아님
                float score = de + Mathf.Abs(dp - 14) * 0.4f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return bestScore < float.MaxValue;
        }
    }
}
