using FluentMigrator;

namespace Lingarr.Migrations.Migrations;

[Migration(27)]
public class M0027_SeedAddRtlMarkers : Migration
{
    public override void Up()
    {
        Insert.IntoTable("settings").Row(new { key = "add_rtl_markers", value = "true" });
    }

    public override void Down()
    {
        Delete.FromTable("settings").Row(new { key = "add_rtl_markers" });
    }
}
