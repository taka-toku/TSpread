using System;
using System.Linq;
using System.Windows.Forms;

namespace TSpread.Tests
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length == 1 && args[0] == "--self-test")
            {
                var results = SpreadGridTests.Run();
                foreach (var result in results)
                    Console.WriteLine(result);
                return results.All(result => result.Passed) ? 0 : 1;
            }

            Application.Run(new GridTestForm());
            return 0;
        }
    }
}
