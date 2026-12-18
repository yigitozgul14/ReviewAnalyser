namespace ReviewAnalysis.Domain;

/// <summary>An application in the store whose reviews are analysed.</summary>
public sealed class App
{
    public App(string storeAppId, string name, string storeCategory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeAppId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(storeCategory);

        StoreAppId = storeAppId;
        Name = name;
        StoreCategory = storeCategory;
    }

    public int Id { get; private set; }

    /// <summary>The store's own identifier, unique across apps.</summary>
    public string StoreAppId { get; private set; }

    public string Name { get; private set; }

    /// <summary>The store's category (e.g. "Finance"); unrelated to <see cref="Category"/>.</summary>
    public string StoreCategory { get; private set; }
}
