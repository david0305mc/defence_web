using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DefenceWeb.Editor
{
    public static class ValidationBuild
    {
        public static void PrepareMaterials()
        {
            foreach(bool glow in new[]{false,true})
            {
                string path="Assets/Resources/DefenceWeb/"+(glow?"Glow":"Surface")+".mat";
                if(AssetDatabase.LoadAssetAtPath<Material>(path)!=null)continue;
                var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){enableInstancing=true};
                if(glow){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",Color.white);}
                AssetDatabase.CreateAsset(material,path);
            }
            AssetDatabase.SaveAssets();
        }
        // CLI: -executeMethod DefenceWeb.Editor.ValidationBuild.Windows -defence-build-output <exe>
        public static void Windows()
        {
            PrepareMaterials();
            var args=Environment.GetCommandLineArgs();string output=null;
            for(int i=0;i+1<args.Length;i++)if(args[i]=="-defence-build-output")output=args[i+1];
            if(string.IsNullOrWhiteSpace(output))throw new ArgumentException("-defence-build-output is required");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{"Assets/Scenes/SampleScene.unity"},locationPathName=output,
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development
            });
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Validation player build failed: "+report.summary.result);
        }
    }
}
