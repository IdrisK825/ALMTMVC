using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ALMTMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddEnquiryPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPriority",
                table: "ContactEnquiries",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPriority",
                table: "ContactEnquiries");
        }
    }
}
