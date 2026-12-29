using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

using Pipeline.Persistence.EntityFrameworkCore;
using Pipeline.Runtime;

namespace Pipeline.Persistence.PostgreSql;

/// <summary>
/// Provides PostgreSQL persistence registration and automatic
/// database initialization for Pipeline.
/// </summary>
public static class PipelinePostgreSqlExtensions
{
    /// <summary>
    /// Selects PostgreSQL persistence and applies the library's
    /// pending database migrations before hosted workers start.
    /// </summary>
    /// <param name="options">
    /// The Pipeline registration options.
    /// </param>
    /// <param name="connectionString">
    /// The PostgreSQL database connection string.
    /// </param>
    /// <param name="configurePostgreSql">
    /// Optional PostgreSQL provider configuration.
    /// Pipeline owns its migrations assembly and schema-version table.
    /// </param>
    /// <returns>
    /// The supplied Pipeline registration options for further
    /// configuration.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="options"/> or
    /// <paramref name="connectionString"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="connectionString"/> is empty or contains
    /// only whitespace.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The Pipeline configuration callback has already completed.
    /// </exception>
    /// <remarks>
    /// Pipeline stores its database objects in the
    /// <c>pipeline</c> schema and records applied migrations in
    /// the <c>SchemaVersions</c> table.
    /// </remarks>
    public static PipelineRegistrationOptions UsePostgreSql(
        this PipelineRegistrationOptions options,
        string connectionString,
        Action<NpgsqlDbContextOptionsBuilder>? configurePostgreSql = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var persistence = PipelinePersistenceConfiguration.PostgreSql(connectionString);

        return options.SelectPersistence(
            persistence,
            services =>
            {
                services.AddDbContextFactory<PipelineDbContext>(
                    db =>
                    {
                        db.UseNpgsql(connectionString, postgres =>
                        {
                            configurePostgreSql?.Invoke(postgres);

                            postgres.MigrationsAssembly(
                                typeof(PipelinePostgreSqlExtensions)
                                    .Assembly
                                    .GetName()
                                    .Name!);

                            postgres.MigrationsHistoryTable(
                                "SchemaVersions",
                                "pipeline");
                        });
                    });

                services.AddPipelineEntityFrameworkCoreServices();
            });
    }
}