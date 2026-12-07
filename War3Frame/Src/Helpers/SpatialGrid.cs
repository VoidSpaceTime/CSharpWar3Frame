using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>
/// 网格空间分区 - 把地图划分为固定大小的格子
/// 每帧由 SpatialGridSystem 重建，GroupHelper 用来查询
///
/// 工作原理：
///   地图 (0,0)~(mapWidth,mapHeight) → 划分为 cellSize×cellSize 的格子
///   每个格子存储该区域内的所有单位 Entity
///   查询时只需遍历目标区域覆盖的几个格子，而非所有单位
///
/// 性能特点：
///   插入: O(1)
///   查询: O(k)，k 为覆盖格子内的单位数
///   重建: O(n)，n 为总单位数
/// </summary>
public class SpatialGrid
{
    /// <summary>格子大小</summary>
    public readonly float cellSize;

    /// <summary>格子大小的倒数（避免每次除法）</summary>
    private readonly float _invCellSize;

    /// <summary>网格数据：格子坐标 → 该格子内的所有 Entity</summary>
    private readonly Dictionary<long, List<Entity>> _cells = new();

    /// <summary>对象池：回收 List 避免 GC</summary>
    private readonly Stack<List<Entity>> _listPool = new();

    /// <summary>当前帧中的单位总数（调试用）</summary>
    public int TotalEntities { get; private set; }

    /// <summary>当前帧中有实体的格子数（调试用）</summary>
    public int ActiveCells => _cells.Count;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="cellSize">格子大小（建议 256~512，接近常用技能范围）</param>
    public SpatialGrid(float cellSize = 256f)
    {
        this.cellSize = cellSize;
        _invCellSize = 1f / cellSize;
    }

    #region 构建（每帧调用）

    /// <summary>
    /// 清空网格（每帧开始时调用）
    /// 将所有 List 回收到池中，避免 GC
    /// </summary>
    public void Clear()
    {
        foreach (var (_, list) in _cells)
        {
            list.Clear();
            _listPool.Push(list);
        }
        _cells.Clear();
        TotalEntities = 0;
    }

    /// <summary>
    /// 插入一个单位到网格中
    /// </summary>
    public void Insert(Entity entity, float x, float y)
    {
        long key = CellKey(x, y);
        if (!_cells.TryGetValue(key, out var list))
        {
            list = _listPool.Count > 0 ? _listPool.Pop() : new List<Entity>(8);
            _cells[key] = list;
        }
        list.Add(entity);
        TotalEntities++;
    }

    #endregion

    #region 查询

    /// <summary>单次查询最多遍历的格子数；超过时改为扫描已占用格子（O(占用数)，避免超大半径失控）。</summary>
    private const int MaxCellSpan = 4096;

    /// <summary>查询圆形区域内的所有 Entity；非有限或负半径直接返回空。</summary>
    public void QueryCircle(float cx, float cy, float radius, List<Entity> results)
    {
        if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(radius) || radius < 0f)
            return;

        if (!TryCellBounds(cx - radius, cy - radius, cx + radius, cy + radius,
                out var minCellX, out var maxCellX, out var minCellY, out var maxCellY))
            return;

        QueryCells(minCellX, maxCellX, minCellY, maxCellY, results,
            new CircleMatch { cx = cx, cy = cy, radiusSq = radius * radius });
    }

    /// <summary>查询矩形区域内的所有 Entity；非有限或负半宽/半高直接返回空。</summary>
    public void QueryRect(float x, float y, float halfW, float halfH, List<Entity> results)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(halfW) || !float.IsFinite(halfH)
            || halfW < 0f || halfH < 0f)
            return;

        var minX = x - halfW;
        var maxX = x + halfW;
        var minY = y - halfH;
        var maxY = y + halfH;

        if (!TryCellBounds(minX, minY, maxX, maxY,
                out var minCellX, out var maxCellX, out var minCellY, out var maxCellY))
            return;

        QueryCells(minCellX, maxCellX, minCellY, maxCellY, results,
            new RectMatch { minX = minX, maxX = maxX, minY = minY, maxY = maxY });
    }

    /// <summary>查询线段范围内的所有 Entity（线宽 = width）；非有限或负宽度直接返回空。</summary>
    public void QueryLine(float startX, float startY, float endX, float endY,
        float width, List<Entity> results)
    {
        if (!float.IsFinite(startX) || !float.IsFinite(startY) || !float.IsFinite(endX)
            || !float.IsFinite(endY) || !float.IsFinite(width) || width < 0f)
            return;

        var halfW = width * 0.5f;
        var minX = MathF.Min(startX, endX) - halfW;
        var maxX = MathF.Max(startX, endX) + halfW;
        var minY = MathF.Min(startY, endY) - halfW;
        var maxY = MathF.Max(startY, endY) + halfW;

        if (!TryCellBounds(minX, minY, maxX, maxY,
                out var minCellX, out var maxCellX, out var minCellY, out var maxCellY))
            return;

        var dx = endX - startX;
        var dy = endY - startY;

        QueryCells(minCellX, maxCellX, minCellY, maxCellY, results,
            new LineMatch
            {
                startX = startX,
                startY = startY,
                dx = dx,
                dy = dy,
                lenSq = dx * dx + dy * dy,
                halfWSq = halfW * halfW
            });
    }

    /// <summary>查询扇形区域内的所有 Entity；非有限或负半径直接返回空。</summary>
    public void QueryCone(float cx, float cy, float dirX, float dirY,
        float radius, float halfAngle, List<Entity> results)
    {
        if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(dirX) || !float.IsFinite(dirY)
            || !float.IsFinite(radius) || !float.IsFinite(halfAngle) || radius < 0f)
            return;

        if (!TryCellBounds(cx - radius, cy - radius, cx + radius, cy + radius,
                out var minCellX, out var maxCellX, out var minCellY, out var maxCellY))
            return;

        QueryCells(minCellX, maxCellX, minCellY, maxCellY, results,
            new ConeMatch
            {
                cx = cx,
                cy = cy,
                dirX = dirX,
                dirY = dirY,
                radiusSq = radius * radius,
                cosHalfAngle = MathF.Cos(halfAngle)
            });
    }

    /// <summary>
    /// 遍历格子并收集命中实体。半径/矩形跨度超过 <see cref="MaxCellSpan"/> 时改为扫描已占用格子，
    /// 保证超大或异常输入下的开销上界是 O(占用格子数) 而不是 O(格子跨度)。
    /// </summary>
    private void QueryCells<T>(int minCellX, int maxCellX, int minCellY, int maxCellY,
        List<Entity> results, T match) where T : struct, ICellMatch
    {
        if (RangeTooLarge(minCellX, maxCellX, minCellY, maxCellY))
        {
            foreach (var (_, list) in _cells)
            {
                foreach (var entity in list)
                {
                    if (entity.IsNull || !entity.TryGetComponent<Position>(out var position))
                        continue;

                    if (match.Match(in position))
                        results.Add(entity);
                }
            }

            return;
        }

        for (var gx = minCellX; gx <= maxCellX; gx++)
        {
            for (var gy = minCellY; gy <= maxCellY; gy++)
            {
                if (!_cells.TryGetValue(PackKey(gx, gy), out var list))
                    continue;

                foreach (var entity in list)
                {
                    if (entity.IsNull || !entity.TryGetComponent<Position>(out var position))
                        continue;

                    if (match.Match(in position))
                        results.Add(entity);
                }
            }
        }
    }

    private interface ICellMatch
    {
        bool Match(in Position position);
    }

    private struct CircleMatch : ICellMatch
    {
        public float cx;
        public float cy;
        public float radiusSq;

        public bool Match(in Position position)
        {
            var dx = position.x - cx;
            var dy = position.y - cy;
            return dx * dx + dy * dy <= radiusSq;
        }
    }

    private struct RectMatch : ICellMatch
    {
        public float minX;
        public float maxX;
        public float minY;
        public float maxY;

        public bool Match(in Position position)
            => position.x >= minX && position.x <= maxX
               && position.y >= minY && position.y <= maxY;
    }

    private struct LineMatch : ICellMatch
    {
        public float startX;
        public float startY;
        public float dx;
        public float dy;
        public float lenSq;
        public float halfWSq;

        public bool Match(in Position position)
            => PointToSegmentDistSq(position.x, position.y, startX, startY, dx, dy, lenSq) <= halfWSq;
    }

    private struct ConeMatch : ICellMatch
    {
        public float cx;
        public float cy;
        public float dirX;
        public float dirY;
        public float radiusSq;
        public float cosHalfAngle;

        public bool Match(in Position position)
        {
            var dx = position.x - cx;
            var dy = position.y - cy;
            var distSq = dx * dx + dy * dy;

            if (distSq > radiusSq)
                return false;

            if (distSq < 0.001f)
                return true;

            var invDist = 1f / MathF.Sqrt(distSq);
            var dot = (dx * invDist) * dirX + (dy * invDist) * dirY;
            return dot >= cosHalfAngle;
        }
    }

    /// <summary>把浮点包围盒转换为格子范围；任一输入非有限时返回 false。</summary>
    private bool TryCellBounds(float minX, float minY, float maxX, float maxY,
        out int minCellX, out int maxCellX, out int minCellY, out int maxCellY)
    {
        minCellX = maxCellX = minCellY = maxCellY = 0;
        if (!float.IsFinite(minX) || !float.IsFinite(minY) || !float.IsFinite(maxX) || !float.IsFinite(maxY))
            return false;

        minCellX = ToCell(minX);
        maxCellX = ToCell(maxX);
        minCellY = ToCell(minY);
        maxCellY = ToCell(maxY);
        return true;
    }

    private int ToCell(float value)
    {
        var scaled = MathF.Floor(value * _invCellSize);
        if (scaled <= int.MinValue) return int.MinValue;
        if (scaled >= int.MaxValue) return int.MaxValue;
        return (int)scaled;
    }

    private static bool RangeTooLarge(int minCellX, int maxCellX, int minCellY, int maxCellY)
    {
        long spanX = (long)maxCellX - minCellX + 1;
        long spanY = (long)maxCellY - minCellY + 1;
        if (spanX <= 0 || spanY <= 0)
            return false;

        return spanX > MaxCellSpan || spanY > MaxCellSpan || spanX * spanY > MaxCellSpan;
    }

    #endregion
    #region 辅助方法

    /// <summary>将世界坐标转换为格子 Key</summary>
    private long CellKey(float x, float y)
    {
        int gx = (int)MathF.Floor(x * _invCellSize);
        int gy = (int)MathF.Floor(y * _invCellSize);
        return PackKey(gx, gy);
    }

    /// <summary>将格子坐标打包为 long（高32位 = x，低32位 = y）</summary>
    private static long PackKey(int gx, int gy)
    {
        return ((long)gx << 32) | (uint)gy;
    }

    /// <summary>点到线段的距离平方</summary>
    private static float PointToSegmentDistSq(float px, float py,
        float sx, float sy, float dx, float dy, float lenSq)
    {
        if (lenSq < 0.001f) // 退化为点
            return (px - sx) * (px - sx) + (py - sy) * (py - sy);

        // 投影参数 t ∈ [0, 1]
        float t = ((px - sx) * dx + (py - sy) * dy) / lenSq;
        t = MathF.Max(0, MathF.Min(1, t));

        // 最近点
        float closestX = sx + t * dx;
        float closestY = sy + t * dy;

        float ex = px - closestX;
        float ey = py - closestY;
        return ex * ex + ey * ey;
    }

    #endregion
}
