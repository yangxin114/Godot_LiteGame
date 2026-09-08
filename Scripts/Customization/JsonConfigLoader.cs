using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Customization
{
    /// <summary>
    /// 通用 JSON 解析工具:目录列举与容错取值。
    /// 所有方法无场景依赖,可 headless 运行。
    /// </summary>
    public static class JsonConfigLoader
    {
        /// <summary>列出目录下所有 .json 文件名(目录不存在返回空表)</summary>
        public static List<string> ListJsonFiles(string dirPath)
        {
            var files = new List<string>();
            using var dir = DirAccess.Open(dirPath);
            if (dir == null) return files;
            dir.ListDirBegin();
            for (var fileName = dir.GetNext(); fileName != ""; fileName = dir.GetNext())
            {
                if (!dir.CurrentIsDir() && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    files.Add(fileName);
            }
            dir.ListDirEnd();
            files.Sort();
            return files;
        }

        /// <summary>读取文件全部文本;失败返回 null</summary>
        public static string ReadAllText(string path)
        {
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null) return null;
            return file.GetAsText();
        }

        /// <summary>从 JsonElement 容错取 string(缺省/类型不符返回 false)</summary>
        public static bool TryGetString(JsonElement obj, string prop, out string value)
        {
            value = "";
            if (obj.ValueKind != JsonValueKind.Object) return false;
            if (!obj.TryGetProperty(prop, out var el)) return false;
            if (el.ValueKind != JsonValueKind.String) return false;
            value = el.GetString() ?? "";
            return true;
        }

        /// <summary>从 JsonElement 容错取 float(仅接受 number;非法返回 false)</summary>
        public static bool TryGetFloat(JsonElement obj, string prop, out float value)
        {
            value = 0f;
            if (obj.ValueKind != JsonValueKind.Object) return false;
            if (!obj.TryGetProperty(prop, out var el)) return false;
            if (el.ValueKind != JsonValueKind.Number) return false;
            try
            {
                value = el.GetSingle();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
