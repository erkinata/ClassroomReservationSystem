using Microsoft.EntityFrameworkCore;

public class PaginatedList<T> : List<T>
{
    public int PageIndex { get; private set; }
    public int TotalPages { get; private set; }

    public PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
    {
        PageIndex = pageIndex;
        TotalPages = (int)Math.Ceiling(count / (double)pageSize);
        AddRange(items);
    }

    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex < TotalPages;

    public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize)
    {
        var count = await source.CountAsync();
        var items = await source
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PaginatedList<T>(items, count, pageIndex, pageSize);
    }

    internal static async Task<PaginatedList<ApplicationUser>> CreateAsync(object allUsers, int v, int userPageSize)
    {
        throw new NotImplementedException();
    }
    public static Task<PaginatedList<T>> CreateFromListAsync(List<T> list, int pageIndex, int pageSize)
{
    var count = list.Count;
    var items = list
        .Skip((pageIndex - 1) * pageSize)
        .Take(pageSize)
        .ToList();

    return Task.FromResult(new PaginatedList<T>(items, count, pageIndex, pageSize));
}
    
}