using FluentMigrator;

namespace Lingarr.Migrations.Migrations;

[Migration(28)]
public class M0028_SeedIncludeMediaMetadata : Migration
{
    public override void Up()
    {
        Insert.IntoTable("settings").Row(new { key = "include_media_metadata", value = "true" });
    }

    public override void Down()
    {
        Delete.FromTable("settings").Row(new { key = "include_media_metadata" });
    }
}
