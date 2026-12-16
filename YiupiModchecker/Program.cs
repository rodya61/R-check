using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace YiupiModchecker;

internal static class Program
{
	[STAThread]
	private static void Main()
	{
		Environment.SetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "0");
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
		ApplicationConfiguration.Initialize();
		Application.ThreadException += delegate(object _, ThreadExceptionEventArgs e)
		{
			if (!IsCultureNoise(e.Exception))
			{
				MessageBox.Show($"Error: {e.Exception.GetType().Name}\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}", "R-check Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
		};
		AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs e)
		{
			if (!(e.ExceptionObject is Exception ex) || !IsCultureNoise(ex))
			{
				MessageBox.Show($"Fatal: {e.ExceptionObject}", "R-check Fatal Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
		};
		Application.Run(new Form1());
	}

	private static bool IsCultureNoise(Exception? ex)
	{
		for (Exception ex2 = ex; ex2 != null; ex2 = ex2.InnerException)
		{
			if (ex2 is CultureNotFoundException)
			{
				return true;
			}
			if (ex2.GetType().Name.Contains("Culture", StringComparison.OrdinalIgnoreCase) && ex2.Message.Contains("culture", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			string message = ex2.Message;
			if (message.Contains("invariant culture", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (message.Contains("invalid culture identifier", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (message.Contains("GlobalizationInvariantMode", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}
