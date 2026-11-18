#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Alcubierre.Editor
{
    /// <summary>
    /// Utilidad de compilación en lote o desde menú para exportar el ejecutable Standalone de Windows (64-bit).
    /// </summary>
    public static class StandaloneBuilder
    {
        private const string OutputFolder = "Builds/Simulador_Alcubierre_Win64";
        private const string ExeName = "SimuladorAlcubierre.exe";

        [MenuItem("Alcubierre/Exportar Ejecutable Windows (Producción)")]
        public static void BuildWindows64()
        {
            string[] scenes = { "Assets/Scenes/SampleScene.unity" };
            Directory.CreateDirectory(OutputFolder);
            string locationPathName = Path.Combine(OutputFolder, ExeName);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = locationPathName,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BUILD_SUCCEEDED] Ejecutable generado en: {Path.GetFullPath(locationPathName)} | Tamaño: {summary.totalSize / (1024f * 1024f):F1} MB | Errores: {summary.totalErrors}");
            }
            else
            {
                Debug.LogError($"[BUILD_FAILED] Resultado: {summary.result} | Errores: {summary.totalErrors} | Advertencias: {summary.totalWarnings}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }
    }
}
#endif
