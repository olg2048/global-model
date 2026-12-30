using System;
using System.IO;

namespace GnrcStudio
{
    // Файловые операции с проектом: удаление в папку _Удалённые.
    public static class ProjectFiles
    {
        public const string DeletedDirName = "_Удалённые";

        // Возвращает папку, куда перенесён проект; при ошибке — пустую строку.
        public static string Delete(string projectsDir, string projectPath, string currentPath, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(projectsDir) || string.IsNullOrEmpty(projectPath))
            {
                error = "Не указан проект.";
                return "";
            }
            if (IsSamePath(projectPath, currentPath))
            {
                error = "Нельзя удалить открытый проект. Сначала откройте другой проект.";
                return "";
            }
            string lockFile = Path.Combine(Path.GetDirectoryName(projectPath), "~$" + Path.GetFileName(projectPath));
            if (File.Exists(lockFile))
            {
                error = "Книга открыта в Excel. Закройте " + Path.GetFileName(projectPath) + " и повторите.";
                return "";
            }

            string target = Path.Combine(projectsDir, DeletedDirName,
                DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + Path.GetFileNameWithoutExtension(projectPath));
            try
            {
                Directory.CreateDirectory(target);
                MoveIfExists(projectPath, Path.Combine(target, Path.GetFileName(projectPath)));
                MoveIfExists(ProjectContext.PathFor(projectPath),
                    Path.Combine(target, Path.GetFileName(ProjectContext.PathFor(projectPath))));
                MoveIfExists(SheetCatalog.PathFor(projectPath),
                    Path.Combine(target, Path.GetFileName(SheetCatalog.PathFor(projectPath))));
                string testsPath = Path.ChangeExtension(projectPath, ".tests.tsv");
                MoveIfExists(testsPath, Path.Combine(target, Path.GetFileName(testsPath)));
                string widthsPath = TestsLayout.WidthsPathFor(projectPath);
                MoveIfExists(widthsPath, Path.Combine(target, Path.GetFileName(widthsPath)));
                string layoutPath = AsusimDeviceLayout.PathFor(projectPath);
                MoveIfExists(layoutPath, Path.Combine(target, Path.GetFileName(layoutPath)));
                try { GlobalContext.Write(projectsDir); } catch { }
                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return "";
            }
        }

        static bool IsSamePath(string first, string second)
        {
            if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
            }
        }

        static void MoveIfExists(string source, string target)
        {
            if (string.IsNullOrEmpty(source) || !File.Exists(source)) return;
            File.Move(source, target);
        }
    }
}
