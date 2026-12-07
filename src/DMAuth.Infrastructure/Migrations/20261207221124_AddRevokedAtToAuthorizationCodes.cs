using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DMAuth.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRevokedAtToAuthorizationCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RevokedAt",
                table: "AuthorizationCodes",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RevokedAt",
                table: "AuthorizationCodes");
        }
    }
}
