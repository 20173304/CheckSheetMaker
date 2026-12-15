using System;
using System.IO;

namespace CheckSheetMaker
{
    internal static class FileWriter
    {
        // Keep the previous file intact if writing the new content fails.
        public static void Save(string path, Action<string> write)
        {
            string temp = path + "." + Guid.NewGuid() + ".tmp";
            try
            {
                write(temp);
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
