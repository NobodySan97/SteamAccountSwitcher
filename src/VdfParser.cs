using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace SteamAccountSwitcher
{
    public class VdfNode
    {
        public string Key { get; set; }
        public string Value { get; set; }
        public List<VdfNode> Children { get; set; }

        public bool IsSection
        {
            get { return Children != null; }
        }

        public VdfNode(string key, string value)
        {
            Key = key;
            Value = value;
            Children = null;
        }

        public VdfNode(string key, List<VdfNode> children)
        {
            Key = key;
            Value = null;
            Children = children;
        }

        public VdfNode Find(string key)
        {
            if (Children == null) return null;
            foreach (VdfNode child in Children)
            {
                if (string.Equals(child.Key, key, StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            return null;
        }

        public string GetString(string key, string defaultValue)
        {
            VdfNode child = Find(key);
            if (child != null && !child.IsSection)
                return child.Value;
            return defaultValue;
        }

        public void SetString(string key, string value)
        {
            if (Children == null)
                Children = new List<VdfNode>();

            VdfNode child = Find(key);
            if (child != null && !child.IsSection)
            {
                child.Value = value;
            }
            else if (child == null)
            {
                Children.Add(new VdfNode(key, value));
            }
        }
    }

    public static class VdfParser
    {
        public static VdfNode ParseFile(string path)
        {
            string text = File.ReadAllText(path, new UTF8Encoding(false));
            return Parse(text);
        }

        public static VdfNode Parse(string text)
        {
            if (text == null)
                throw new FormatException("Contenuto VDF nullo.");

            int pos = 0;
            List<VdfNode> roots = ParseBlock(text, ref pos, false);
            return new VdfNode("__root__", roots);
        }

        private static List<VdfNode> ParseBlock(string text, ref int pos, bool stopAtBrace)
        {
            List<VdfNode> nodes = new List<VdfNode>();
            int len = text.Length;
            bool closedBrace = false;

            while (pos < len)
            {
                SkipWhitespaceAndComments(text, ref pos);
                if (pos >= len) break;

                char ch = text[pos];
                if (ch == '}')
                {
                    pos++;
                    if (!stopAtBrace)
                        throw new FormatException("Carattere '}' inatteso nel file VDF alla posizione " + pos + ".");
                    closedBrace = true;
                    break;
                }
                if (ch == '{')
                {
                    throw new FormatException("Carattere '{' inatteso senza chiave nel file VDF alla posizione " + pos + ".");
                }

                string key = ReadToken(text, ref pos);
                if (key == null)
                    throw new FormatException("Chiave VDF non valida alla posizione " + pos + ".");

                SkipWhitespaceAndComments(text, ref pos);
                if (pos >= len)
                    throw new FormatException("Fine file inattesa dopo la chiave VDF '" + key + "'.");

                if (text[pos] == '{')
                {
                    pos++;
                    List<VdfNode> children = ParseBlock(text, ref pos, true);
                    nodes.Add(new VdfNode(key, children));
                }
                else if (text[pos] == '}')
                {
                    throw new FormatException("Valore mancante per la chiave VDF '" + key + "'.");
                }
                else
                {
                    string val = ReadToken(text, ref pos);
                    if (val == null)
                        throw new FormatException("Valore VDF non valido per la chiave '" + key + "'.");
                    nodes.Add(new VdfNode(key, val));
                }
            }

            if (stopAtBrace && !closedBrace)
                throw new FormatException("Sezione VDF non chiusa (manca '}').");

            return nodes;
        }

        private static void SkipWhitespaceAndComments(string text, ref int pos)
        {
            int len = text.Length;
            while (pos < len)
            {
                char ch = text[pos];
                if (char.IsWhiteSpace(ch))
                {
                    pos++;
                    continue;
                }
                if (ch == '/' && pos + 1 < len && text[pos + 1] == '/')
                {
                    pos += 2;
                    while (pos < len && text[pos] != '\n' && text[pos] != '\r')
                        pos++;
                    continue;
                }
                break;
            }
        }

        private static string ReadToken(string text, ref int pos)
        {
            int len = text.Length;
            SkipWhitespaceAndComments(text, ref pos);
            if (pos >= len) return null;

            if (text[pos] == '"')
            {
                pos++;
                StringBuilder sb = new StringBuilder();
                while (pos < len)
                {
                    char ch = text[pos++];
                    if (ch == '\\')
                    {
                        if (pos >= len)
                            throw new FormatException("Sequenza di escape incompleta nel file VDF.");
                        char next = text[pos++];
                        if (next == 'n') sb.Append('\n');
                        else if (next == 'r') sb.Append('\r');
                        else if (next == 't') sb.Append('\t');
                        else sb.Append(next);
                    }
                    else if (ch == '"')
                    {
                        return sb.ToString();
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                throw new FormatException("Stringa VDF non chiusa (manca '\"').");
            }
            else
            {
                int start = pos;
                while (pos < len && !char.IsWhiteSpace(text[pos]) && text[pos] != '{' && text[pos] != '}' && text[pos] != '"')
                {
                    if (text[pos] == '/' && pos + 1 < len && text[pos + 1] == '/')
                        break;
                    pos++;
                }
                if (pos == start) return null;
                return text.Substring(start, pos - start);
            }
        }

        public static string Serialize(VdfNode root)
        {
            StringBuilder sb = new StringBuilder();
            if (root.Children != null)
            {
                foreach (VdfNode node in root.Children)
                {
                    WriteNode(sb, node, 0);
                }
            }
            return sb.ToString();
        }

        private static void WriteNode(StringBuilder sb, VdfNode node, int indent)
        {
            string pad = new string('\t', indent);
            if (node.IsSection)
            {
                sb.Append(pad).Append('"').Append(Escape(node.Key)).Append('"').Append("\r\n");
                sb.Append(pad).Append("{\r\n");
                foreach (VdfNode child in node.Children)
                {
                    WriteNode(sb, child, indent + 1);
                }
                sb.Append(pad).Append("}\r\n");
            }
            else
            {
                sb.Append(pad).Append('"').Append(Escape(node.Key)).Append('"').Append("\t\t")
                  .Append('"').Append(Escape(node.Value ?? "")).Append('"').Append("\r\n");
            }
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 4);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\\') sb.Append("\\\\");
                else if (ch == '"') sb.Append("\\\"");
                else if (ch == '\n') sb.Append("\\n");
                else if (ch == '\r') sb.Append("\\r");
                else if (ch == '\t') sb.Append("\\t");
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static void WriteFileAtomic(string path, VdfNode root)
        {
            string content = Serialize(root);
            byte[] bytes = new UTF8Encoding(false).GetBytes(content);
            string tempPath = path + ".tmp." + Guid.NewGuid().ToString("N");

            try
            {
                using (FileStream fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                Exception lastEx = null;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        if (File.Exists(path))
                        {
                            File.Replace(tempPath, path, null, true);
                        }
                        else
                        {
                            File.Move(tempPath, path);
                        }
                        return;
                    }
                    catch (IOException ex)
                    {
                        lastEx = ex;
                        Thread.Sleep(250);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        lastEx = ex;
                        Thread.Sleep(250);
                    }
                }
                if (lastEx != null) throw lastEx;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch { }
            }
        }
    }
}
