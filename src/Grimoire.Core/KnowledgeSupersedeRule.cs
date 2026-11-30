namespace Grimoire.Core;

public static class KnowledgeSupersedeRule
{
    public static bool Flags(int workedCount, int failedCount) =>
        failedCount >= 2 && failedCount > 3 * workedCount;

    public static bool Flags(KnowledgeRecord record) =>
        Flags(record.WorkedCount, record.FailedCount);
}
