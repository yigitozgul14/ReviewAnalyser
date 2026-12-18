namespace ReviewAnalysis.IntegrationTests;

/// <summary>Test classes in this collection share one API and one database container.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
