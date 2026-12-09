using System.IO;
using System.Reflection;
using log4net;
using log4net.Config;
using log4net.Repository;
using SerialDemo.Forms;

namespace SerialDemo
{
    internal class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            ConfigureLogging();
            HookGlobalExceptionHandlers();

            Application.Run(new MainForm());
        }

        /// <summary>
        /// 初始化日志。
        /// 路径一律基于 <see cref="AppContext.BaseDirectory"/>，不依赖当前工作目录——
        /// 从快捷方式或计划任务启动时，工作目录往往不是程序目录。
        /// </summary>
        private static void ConfigureLogging()
        {
            // 日志写到 %AppData%，装到 Program Files 下也不会因无写权限而丢失
            string logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SerialDemo", "Logs");

            try
            {
                Directory.CreateDirectory(logDirectory);
            }
            catch
            {
                // 建目录失败就退回程序目录，至少还能记日志
                logDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
            }

            GlobalContext.Properties["LogDir"] = logDirectory;

            ILoggerRepository repository = LogManager.GetRepository(Assembly.GetExecutingAssembly());
            string externalConfig = Path.Combine(AppContext.BaseDirectory, "log4net.config");

            if (File.Exists(externalConfig))
            {
                // 用户放了自己的配置就优先用
                XmlConfigurator.Configure(repository, new FileInfo(externalConfig));
                return;
            }

            // 否则用嵌入在 exe 里的默认配置
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("SerialDemo.log4net.config");

            if (stream != null)
                XmlConfigurator.Configure(repository, stream);
        }

        /// <summary>
        /// 兜住未处理异常：分发给别人的软件，崩溃时至少要留下日志和一句人话，
        /// 而不是静默消失或弹 .NET 的原始错误框。
        /// </summary>
        private static void HookGlobalExceptionHandlers()
        {
            Application.ThreadException += (_, e) => ReportFatal(e.Exception);

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    ReportFatal(ex);
            };
        }

        private static void ReportFatal(Exception ex)
        {
            try
            {
                LogManager.GetLogger(typeof(Program)).Fatal("未处理异常", ex);
            }
            catch
            {
                // 日志本身失败时不再抛，避免二次崩溃
            }

            MessageBox.Show(
                $"程序遇到未处理的错误：\n\n{ex.Message}\n\n详细信息已写入日志文件。",
                "错误",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
