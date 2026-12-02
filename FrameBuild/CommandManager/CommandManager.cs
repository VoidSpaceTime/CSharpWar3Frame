using War3Frame;

namespace War3FrameBuild.CommandManager
{
    public partial class CommandManager
    {
        internal War3FrameBuild.Execution.IProcessRunner ProcessRunner { get; set; } = new War3FrameBuild.Execution.ProcessRunner();
        internal TimeSpan LaunchInterval { get; set; } = TimeSpan.FromSeconds(1);
        /// <summary>客户端进程 ID 快照；返回 null 表示无法核实。测试可替换。</summary>
        internal Func<string, IReadOnlySet<int>?> ClientProcessIds { get; set; } = War3FrameBuild.Execution.ClientProcessProbe.TrySnapshot;
        /// <summary>启动后等待新客户端出现的上限，默认 10 秒。</summary>
        internal TimeSpan LaunchVerifyTimeout { get; set; } = TimeSpan.FromSeconds(10);
        private string? _workingBuildPath;
        internal string WorkingBuildPath => _workingBuildPath ?? BuildDstPath;
        public ConfigPath Config { get; set; }
        public string ProjectName { get; set; }
        public string Vendor { get; set; }
        /// <summary>
        /// 临时目录 Temp->
        /// </summary>
        public string Temp { get; set; }
        /// <summary>
        /// 临时项目目录
        /// </summary>
        public string TempProjectBuildPath { get; set; }
        /// <summary>
        /// Projects目录 Pwd->Projects
        /// </summary>
        public string Projects { get; set; }
        public string TemplateDemo { get; set; }
        public string Template { get; set; }
        public string PwdProject { get; set; }
        public BuildModeEnum BuildMode { get; set; }

        public War3Sounds War3SoundsYaml { get; set; }
        /// <summary>
        /// 构建项目目录 Temp->Mode->Project
        /// </summary>
        public string BuildDstPath { get; set; }
        //public Assets AssetsPathConfig { get; set; }
        public bool IsSkip { get; set; }
        public CommandManager(ConfigPath configPath, string project, BuildModeEnum buildMode = BuildModeEnum.Test)
        {
            if (project is "." or ".." || Path.IsPathRooted(project) || project != Path.GetFileName(project)
                || project.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("项目名必须是单个目录名", nameof(project));
            Config = configPath;
            ProjectName = project;
            Vendor = Path.Combine(Config.Pwd, "Vendor");
            Projects = Path.Combine(Config.Pwd, "Projects");
            TemplateDemo = Path.Combine(Projects, "demo");
            Template = Path.Combine(Config.Pwd, "FrameBuild", "Template");
            Temp = Path.Combine(Config.Pwd, ".temp");
            PwdProject = Path.Combine(Projects, ProjectName);
            TempProjectBuildPath = Path.Combine(Temp, ProjectName);
            BuildMode = buildMode;
            BuildDstPath = Path.Combine(Temp, BuildMode.ToString(), ProjectName);
            IsSkip = false;
        }

        public class War3Sounds
        {
            public List<SoundItem> sounds { get; set; }
        }

        public class SoundItem
        {
            public string path { get; set; }
            public int duration { get; set; }
        }
    }
}
