using log4net;
using log4net.Config;
using SerialDemo.Forms;
using System.Reflection;

namespace SerialDemo
{
    internal class Program
    {
        [STAThread]
        static void  Main(string[] args)
        {

            ApplicationConfiguration.Initialize();
            // 加载配置文件

            var logRepository = log4net.LogManager.GetRepository(Assembly.GetExecutingAssembly());
            XmlConfigurator.Configure(logRepository, new FileInfo("log4net.config"));
            Application.Run(new MainForm());




        }
    }
}
