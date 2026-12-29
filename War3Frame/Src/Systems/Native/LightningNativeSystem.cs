using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Library.Api;
using War3Frame.Systems;

namespace War3Frame.Systems.Native;

/// <summary>
/// 闪电链原生连线执行系统：消费 LightningVisualRequest 创建 AddLightningEx 并维护到期销毁。
/// 唯一 native 创建/销毁点；HandleAdd 紧邻创建，HandleRemove 紧邻销毁。
/// </summary>
[SystemRegister(SystemKind.Interval, 0)]
public class LightningNativeSystem : QuerySystem<LightningVisualRequest>, ITimedSystem
{
    public float Interval => 0.02f;

    private readonly List<(Entity entity, LightningVisualRequest request)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();

        Query.ForEachEntity((ref LightningVisualRequest request, Entity entity) =>
        {
            _pending.Add((entity, request));
        });

        for (var i = 0; i < _pending.Count; i++)
        {
            var entity = _pending[i].entity;
            var request = _pending[i].request;
            if (entity.IsNull)
                continue;

            if (!request.created)
            {
                if (string.IsNullOrWhiteSpace(request.codeName)
                    || !HasNativeEndpoint(request.from)
                    || !HasNativeEndpoint(request.to))
                {
                    entity.DeleteEntity();
                    continue;
                }

                // checkVisibility=false：所有客户端按同一 ECS 请求创建/销毁句柄，避免本地视野影响锁步实体集合。
                var bolt = JassApi.AddLightningEx(request.codeName, false,
                    request.fromX, request.fromY, request.fromZ,
                    request.toX, request.toY, request.toZ);
                if (bolt.Handle == IntPtr.Zero)
                {
                    entity.DeleteEntity();
                    continue;
                }

                HandleHelper.HandleAdd(bolt);
                // 先记录句柄与生命周期，再设置颜色；后续原生异常不丢已登记句柄，到期仍可回收。
                request.bolt = bolt;
                request.created = true;
                request.released = false;
                request.destroyAttempts = 0;
                request.remaining = ChainLightningHelper.NormalizeDuration(request.duration);
                entity.AddComponent(request);
                try
                {
                    JassApi.SetLightningColor(bolt, request.red, request.green, request.blue, request.alpha);
                }
                catch
                {
                    // 着色失败不中断本轮其他系统；已登记句柄仍按生命周期回收。
                }
                continue;
            }

            if (request.remaining > 0f)
            {
                request.remaining -= Tick.deltaTime;
                if (request.remaining > 0f)
                {
                    entity.AddComponent(request);
                    continue;
                }
            }

            if (request.destroyCooldown > 0f)
            {
                request.destroyCooldown -= Tick.deltaTime;
                if (request.destroyCooldown > 0f)
                {
                    entity.AddComponent(request);
                    continue;
                }
            }

            if (!request.released)
            {
                HandleHelper.HandleRemove(request.bolt);
                request.released = true;
                entity.AddComponent(request);
            }

            var destroyed = false;
            try
            {
                destroyed = JassApi.DestroyLightning(request.bolt);
            }
            catch
            {
                destroyed = false;
            }

            if (destroyed)
            {
                entity.DeleteEntity();
                continue;
            }

            // 销毁失败保留唯一清理记录并退避重试，不丢弃仍可能存活的句柄。
            request.destroyAttempts++;
            request.destroyCooldown = MathF.Min(5f, 0.5f * MathF.Pow(2f, request.destroyAttempts - 1));
            entity.AddComponent(request);
        }
    }

    /// <summary>闪电端点必须是仍存在、带有效 UnitNative 句柄的单位。</summary>
    private static bool HasNativeEndpoint(Entity endpoint)
    {
        return !endpoint.IsNull
               && endpoint.TryGetComponent<UnitNative>(out var native)
               && native.unit is not null
               && native.unit.Handle != IntPtr.Zero;
    }
}
