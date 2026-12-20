namespace GanvestCompany
{
    internal static class GanvestLog
    {
        internal static void Info(string message)
        {
            if (GanvestPlugin.LoggerInstance != null)
            {
                GanvestPlugin.LoggerInstance.LogInfo(message);
            }
        }
    }
}
