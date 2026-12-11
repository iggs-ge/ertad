using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ertad.Data.Migrations
{
    /// <summary>TECHNICAL.md 0, version 5.1: an old one-line address of the form "14 Vine Street, flat 3, …" becomes street, number and flat with its keys
    /// (the rule of Domain/Addresses.cs in SQL). Text of another form stays in `address`, fields null, and is asked again (M-10.1). No schema change.</summary>
    public partial class AddressFields : Migration
    {
        /// <summary>street_key of Addresses.StreetKey for a text column or value; checked against the C# rule by AddressTests.</summary>
        public static string StreetKeySql(string street) =>
            $"trim(regexp_replace(regexp_replace(' ' || regexp_replace(lower({street}), '[[:punct:][:space:]]+', ' ', 'g') || ' ', ' (st|str|street|ქ|ქუჩა)(?= )', ' street', 'g'), ' +', ' ', 'g'))";

        public static string NumberKeySql(string number) => $"regexp_replace(lower({number}), '[[:space:]]+', '', 'g')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                WITH parsed AS (
                  SELECT id, area_id, trim(m[1]) AS number, trim(m[2]) AS street, nullif(trim(m[4]), '') AS flat
                  FROM (SELECT id, area_id, regexp_match(address, '^[[:space:]]*([0-9]+[[:alpha:]]?)[[:space:]]+([^,]+)(,[[:space:]]*flat[[:space:]]+([^,]+))?(,.*)?$', 'i') AS m
                        FROM households WHERE street IS NULL AND address IS NOT NULL) x
                  WHERE m IS NOT NULL AND {StreetKeySql("m[2]")} <> '')
                UPDATE households h SET street = p.street, number = p.number, flat = p.flat,
                  address = p.number || ' ' || p.street || coalesce(', flat ' || p.flat, ''),
                  building_key = h.area_id || '|' || {StreetKeySql("p.street")} || '|' || {NumberKeySql("p.number")},
                  street_key = h.area_id || '|' || {StreetKeySql("p.street")}
                FROM parsed p WHERE p.id = h.id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE households SET street = NULL, number = NULL, flat = NULL, building_key = NULL, street_key = NULL;");
        }
    }
}
