using System;
using System.Collections.Generic;
using System.Text;

namespace War3Frame;

/// <summary>
/// 同步批量载荷的纯编解码。
/// 外层用 "||" 分隔多条消息，内层单条消息仍用 "|" 分隔字段；
/// 单次载荷不超过 512 字符，超出的消息留待下一轮发送。
/// </summary>
public static class SyncBatch
{
    /// <summary>外层批量消息分隔符；单条消息字段内不得出现。</summary>
    public const string MessageSeparator = "||";

    /// <summary>单次同步载荷的最大字符数。</summary>
    public const int MaxPayloadLength = 512;

    /// <summary>单 prefix 待发队列的最大条数，超限丢弃最旧消息。</summary>
    public const int MaxPendingMessages = 64;

    /// <summary>
    /// 按顺序拼接不超过长度上限的消息。
    /// 返回载荷与本次消费的消息条数；单条自身超限时原样返回该条。
    /// </summary>
    public static string BuildPayload(IReadOnlyList<string> messages, out int consumed)
    {
        consumed = 0;
        if (messages == null || messages.Count == 0)
            return string.Empty;

        var builder = new StringBuilder();
        foreach (var message in messages)
        {
            if (message.Length > MaxPayloadLength)
            {
                // 单条超限不拆分，保持字段结构；前面已有消息时留到下一轮。
                if (consumed == 0)
                {
                    consumed = 1;
                    return message;
                }

                break;
            }

            var extra = consumed == 0 ? message.Length : MessageSeparator.Length + message.Length;
            if (builder.Length + extra > MaxPayloadLength)
                break;

            if (consumed > 0)
                builder.Append(MessageSeparator);
            builder.Append(message);
            consumed++;
        }

        return builder.ToString();
    }

    /// <summary>把同步数据拆成多条消息，跳过空片段；不含分隔符时视为单条。</summary>
    public static IReadOnlyList<string> SplitPayload(string? data)
    {
        if (string.IsNullOrEmpty(data))
            return Array.Empty<string>();

        var parts = data.Split(MessageSeparator, StringSplitOptions.None);
        var result = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            if (part.Length > 0)
                result.Add(part);
        }

        return result;
    }
}
