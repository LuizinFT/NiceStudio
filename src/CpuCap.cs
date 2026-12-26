using System;

namespace StudioChroma
{
    /// <summary>
    /// Mantido por compatibilidade com chamadas antigas. O NiceStudio nao deve
    /// limitar CPU nem reduzir a prioridade do Roblox Studio.
    /// </summary>
    public static class CpuCap
    {
        public const int MaxPercent = 100;

        public static void EnforceOnStudioProcesses()
        {
            // Intencionalmente desativado: limitar o Studio reduz FPS e atrasa a camera.
        }

        public static string DescribeActive()
        {
            return "Limite de CPU do Studio: desativado.";
        }
    }
}
