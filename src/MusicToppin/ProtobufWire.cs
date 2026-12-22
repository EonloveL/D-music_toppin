using System.Text;

namespace MusicToppin;

/// <summary>极简只读 protobuf wire-format 解析：无第三方依赖，安全跳过未知字段，坏数据一律返回 false。</summary>
internal static class ProtobufWire
{
    public static bool TryDecodeBase64(string base64, out byte[] bytes)
    {
        bytes = null;
        if (string.IsNullOrWhiteSpace(base64) || base64.Length > 131072) return false;
        try
        {
            bytes = Convert.FromBase64String(base64);
            return bytes.Length > 0;
        }
        catch
        {
            bytes = null;
            return false;
        }
    }

    /// <summary>从 JSON 的 data.pb（兼容 data.data.pb 包装）取出 base64 protobuf 字节。</summary>
    public static bool TryGetPbBytes(JsonValue data, out byte[] bytes)
    {
        bytes = null;
        if (data == null || data.Kind != JsonKind.Object) return false;

        string base64 = data["pb"] != null ? data["pb"].AsString : null;
        if (string.IsNullOrEmpty(base64) && data["data"] != null && data["data"].Kind == JsonKind.Object &&
            data["data"]["pb"] != null)
        {
            base64 = data["data"]["pb"].AsString;
        }
        return TryDecodeBase64(base64, out bytes);
    }

    /// <summary>InteractWord（INTERACT_WORD_V2）：uid=1，uname=2，msg_type=5。</summary>
    public static bool TryParseInteractWord(byte[] pb, out long uid, out string userName, out int msgType)
    {
        uid = 0;
        userName = "";
        msgType = 0;
        if (pb == null || pb.Length == 0) return false;

        var offset = 0;
        while (offset < pb.Length)
        {
            ulong tag;
            if (!TryReadVarint(pb, ref offset, out tag)) return false;
            var field = (int)(tag >> 3);
            var wire = (int)(tag & 7);
            if (field <= 0) return false;

            if (field == 1 && wire == 0)
            {
                ulong v;
                if (!TryReadVarint(pb, ref offset, out v)) return false;
                uid = (long)v;
            }
            else if (field == 2 && wire == 2)
            {
                string s;
                if (!ReadString(pb, ref offset, out s)) return false;
                userName = s;
            }
            else if (field == 5 && wire == 0)
            {
                ulong v;
                if (!TryReadVarint(pb, ref offset, out v)) return false;
                msgType = (int)v;
            }
            else if (!SkipValue(wire, pb, ref offset))
            {
                return false;
            }
        }

        userName = (userName ?? "").Trim();
        return uid > 0 && userName.Length > 0 && msgType >= 1 && msgType <= 6;
    }

    /// <summary>SendGiftBroadcast（SEND_GIFT_V2）：uid=1，uname=2，gift_list=10（GiftItem.gift_name=2，num=3）。</summary>
    public static bool TryParseGiftBroadcast(byte[] pb, out long uid, out string userName, out string giftName, out int num)
    {
        uid = 0;
        userName = "";
        giftName = "";
        num = 0;
        if (pb == null || pb.Length == 0) return false;

        var offset = 0;
        while (offset < pb.Length)
        {
            ulong tag;
            if (!TryReadVarint(pb, ref offset, out tag)) return false;
            var field = (int)(tag >> 3);
            var wire = (int)(tag & 7);
            if (field <= 0) return false;

            if (field == 1 && wire == 0)
            {
                ulong v;
                if (!TryReadVarint(pb, ref offset, out v)) return false;
                uid = (long)v;
            }
            else if (field == 2 && wire == 2)
            {
                string s;
                if (!ReadString(pb, ref offset, out s)) return false;
                userName = s;
            }
            else if (field == 10 && wire == 2)
            {
                int end;
                if (!ReadSubMessageBounds(pb, ref offset, out end)) return false;
                string itemName;
                int itemNum;
                if (!ParseGiftItem(pb, ref offset, end, out itemName, out itemNum)) return false;
                offset = end;
                if (giftName.Length == 0 && itemName.Length > 0)
                {
                    giftName = itemName;
                    num = itemNum;
                }
            }
            else if (!SkipValue(wire, pb, ref offset))
            {
                return false;
            }
        }

        userName = (userName ?? "").Trim();
        giftName = (giftName ?? "").Trim();
        return uid > 0 || userName.Length > 0;
    }

    private static bool ParseGiftItem(byte[] pb, ref int offset, int end, out string name, out int num)
    {
        name = "";
        num = 0;
        while (offset < end)
        {
            ulong tag;
            if (!TryReadVarint(pb, ref offset, out tag)) return false;
            var field = (int)(tag >> 3);
            var wire = (int)(tag & 7);
            if (field <= 0) return false;

            if (field == 2 && wire == 2)
            {
                string s;
                if (!ReadString(pb, ref offset, out s)) return false;
                if (name.Length == 0) name = s;
            }
            else if (field == 3 && wire == 0)
            {
                ulong v;
                if (!TryReadVarint(pb, ref offset, out v)) return false;
                if (num == 0) num = v > int.MaxValue ? int.MaxValue : (int)v;
            }
            else if (!SkipValue(wire, pb, ref offset))
            {
                return false;
            }
        }
        return offset == end;
    }

    private static bool ReadSubMessageBounds(byte[] pb, ref int offset, out int end)
    {
        end = 0;
        ulong len;
        if (!TryReadVarint(pb, ref offset, out len)) return false;
        if (len > (ulong)(pb.Length - offset)) return false;
        end = offset + (int)len;
        return true;
    }

    private static bool ReadString(byte[] pb, ref int offset, out string value)
    {
        value = "";
        int end;
        if (!ReadSubMessageBounds(pb, ref offset, out end)) return false;
        value = Encoding.UTF8.GetString(pb, offset, end - offset);
        offset = end;
        return true;
    }

    private static bool SkipValue(int wire, byte[] pb, ref int offset)
    {
        switch (wire)
        {
            case 0:
                ulong ignore;
                return TryReadVarint(pb, ref offset, out ignore);
            case 1:
                if (pb.Length - offset < 8) return false;
                offset += 8;
                return true;
            case 2:
                int end;
                if (!ReadSubMessageBounds(pb, ref offset, out end)) return false;
                offset = end;
                return true;
            case 5:
                if (pb.Length - offset < 4) return false;
                offset += 4;
                return true;
            default:
                return false;
        }
    }

    private static bool TryReadVarint(byte[] pb, ref int offset, out ulong value)
    {
        value = 0;
        for (var i = 0; i < 10; i++)
        {
            if (offset >= pb.Length) return false;
            var b = pb[offset++];
            if (i == 9 && b > 1) return false; // uint64 溢出
            value |= (ulong)(b & 0x7F) << (i * 7);
            if ((b & 0x80) == 0) return true;
        }
        return false;
    }
}
