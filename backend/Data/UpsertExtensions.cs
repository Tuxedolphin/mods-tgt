using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public static class UpsertExtensions
{
    /// <summary>Updates a row, or inserts it if there is none, even when another request inserts it first.</summary>
    /// <param name="update">Updates the row and returns how many rows it changed.</param>
    public static async Task UpsertAsync<T>(this AppDbContext context, Func<Task<int>> update, Func<T> create)
        where T : class
    {
        if (await update() > 0)
            return;

        var entry = context.Add(create());
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (await update() == 0)
                throw;
        }
    }
}
