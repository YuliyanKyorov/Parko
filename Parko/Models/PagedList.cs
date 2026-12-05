using System.Collections;
using Microsoft.EntityFrameworkCore;

namespace Parko.Models;

public interface IPagedList
{
    int PageNumber { get; }

    int TotalPages { get; }

    int TotalCount { get; }
}

public class PagedList<T> : IPagedList, IReadOnlyList<T>
{
    private readonly List<T> _items;

    private PagedList(List<T> items, int totalCount, int pageNumber, int totalPages)
    {
        _items = items;
        TotalCount = totalCount;
        PageNumber = pageNumber;
        TotalPages = totalPages;
    }

    public int PageNumber { get; }

    public int TotalPages { get; }

    public int TotalCount { get; }

    public int Count => _items.Count;

    public T this[int index] => _items[index];

    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // The source must already be ordered, otherwise pages are not stable.
    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> source, int pageNumber, int pageSize)
    {
        var totalCount = await source.CountAsync();
        var (page, totalPages) = Clamp(totalCount, pageNumber, pageSize);
        var items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedList<T>(items, totalCount, page, totalPages);
    }

    public static PagedList<T> Create(IReadOnlyCollection<T> source, int pageNumber, int pageSize)
    {
        var (page, totalPages) = Clamp(source.Count, pageNumber, pageSize);
        var items = source.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedList<T>(items, source.Count, page, totalPages);
    }

    private static (int Page, int TotalPages) Clamp(int totalCount, int pageNumber, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        return (Math.Clamp(pageNumber, 1, totalPages), totalPages);
    }
}
