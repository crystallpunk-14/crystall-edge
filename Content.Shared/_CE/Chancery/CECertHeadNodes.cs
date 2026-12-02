namespace Content.Shared._CE.Chancery;

/// <summary>
/// The staff of a working department without its head, whoever the head is and even while there is one. The department is
/// the one of the job chosen in a field of the form or of the job a chosen resident holds now.
/// Counts the people a head is changed by: the head never signs for their own removal.
/// </summary>
public sealed partial class CESignerGroupStaff : CESignerGroup
{
    /// <summary>
    /// Key of a job field: the department of that job.
    /// </summary>
    [DataField]
    public string? JobField;

    /// <summary>
    /// Key of a resident field: the department of the job the resident holds now.
    /// </summary>
    [DataField]
    public string? ResidentField;

    [DataField(required: true)]
    public LocId GroupName;

    public override LocId Name => GroupName;

    public override HashSet<uint> GetMembers(CECertContext ctx)
    {
        var result = new HashSet<uint>();

        string? job = null;
        if (JobField != null)
        {
            ctx.Values.TryGetValue(JobField, out job);
        }
        else if (ResidentField != null &&
                 ctx.Values.TryGetValue(ResidentField, out var raw) &&
                 uint.TryParse(raw, out var id))
        {
            foreach (var resident in ctx.Residents)
            {
                if (resident.Id == id)
                {
                    job = resident.Job;
                    break;
                }
            }
        }

        if (!CEWorkDepartmentPrototype.TryFindByJob(ctx.Proto, job, out var work))
            return result;

        foreach (var resident in ctx.Residents)
        {
            if (work.IsStaff(ctx.Proto, resident.Job))
                result.Add(resident.Id);
        }

        return result;
    }
}
