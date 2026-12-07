using UnityEngine;
namespace PhysicalAssembly
{
    [CreateAssetMenu(menuName = "MetaHackathon/Factory/Test car")]
    public sealed class SandboxTestCarAsset : ScriptableObject
    {
        public AssemblySaveV1 Assembly = new();
    }
}
