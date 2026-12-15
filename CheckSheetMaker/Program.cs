using System;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }

    }
}
