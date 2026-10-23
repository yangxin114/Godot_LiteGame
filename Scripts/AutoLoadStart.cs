using Godot;
using Audio;
using System.IO;
using Logs;
public partial class AutoLoadStart : Node
{
	public override void _Ready()
	{
		//init log system
		InitLog();

		// 同步挂载 GameRoot(服务托管),保证主场景 Ready 前可访问;仅在没有有效主根时创建
		InitGameRoot();

		// 在游戏启动时初始化并加入 AudioManager（若你更喜欢 Autoload，可以在项目设置中设置）
		if (AudioManager.Instance == null)
		{
			var audio = new AudioManager();
			audio.Name = "AudioManager";
			// 将其挂到根节点，保证在全局可访问
			GetTree().Root.CallDeferred("add_child", audio);
		}

		// 初始化 SceneManager（如果未在 Autoload 中配置）
		if (Scenes.SceneManager.Instance == null)
		{
			var sm = new Scenes.SceneManager();
			sm.Name = "SceneManager";
			GetTree().Root.CallDeferred("add_child", sm);
		}

		// 初始化 LevelManager（关卡推进状态机,常驻根节点）
		if (Scenes.LevelManager.Instance == null)
		{
			var lm = new Scenes.LevelManager();
			lm.Name = "LevelManager";
			GetTree().Root.CallDeferred("add_child", lm);
		}

		// 这里可以加入其它启动初始化逻辑
	}

	/// <summary>创建并同步加入 GameRoot(子节点形式挂载,随 Autoload 常驻)</summary>
	private void InitGameRoot()
	{
		if (Core.GameRoot.I != null && GodotObject.IsInstanceValid(Core.GameRoot.I)) return;
		var gameRoot = new Core.GameRoot { Name = "GameRoot" };
		AddChild(gameRoot);
	}



	public void InitLog(){
    // user:// 是 Godot 的可写路径，建议将日志放在 user:// 下
    var userPath = ProjectSettings.GlobalizePath("user://"); // 修改为 GlobalizePath
    var logDir = Path.Combine(userPath, "logs");
	if(!Directory.Exists(logDir)){
		Directory.CreateDirectory(logDir);
	}
    var logPath = Path.Combine(logDir, "game.log");

    // 初始化日志系统：设置最小等级、日志文件路径、是否打印到控制台
    // 默认 Info 减少运行噪音；调试等级通过显式修改此处代码入口选择，不改 project.godot
    LogManager.Initialize(LogLevel.Info, filePath: logPath, enableConsole: true);

    // 注册远程上报回调（可选）
    ErrorReporter.RegisterRemoteReporter(payload =>
    {
        // 注意：不要在此回调中直接使用 Godot 对象（线程/上下文问题）
        // 可将 payload 放入队列或启动协程/线程进行网络发送
    });

    // 将性能监控节点加入场景树，以自动周期性记录性能数据
    // var perf = new Logs.PerformanceMonitor { LogInterval = 5.0f };
    // GetTree().Root.AddChild(perf);

    // 可选：添加屏幕面板用于实时调试
    // var panel = new Logs.FPSMemoryPanel { StartVisible = true };
    // GetTree().Root.AddChild(panel);

    Logs.Logger2.Info("游戏已启动");
}

}
