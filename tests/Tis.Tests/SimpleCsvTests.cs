using System.Text;
using Tis.Application.Common;

namespace Tis.Tests;

public class SimpleCsvTests
{
    private static List<string[]> Parse(string text) => SimpleCsv.Parse(new MemoryStream(new UTF8Encoding(false).GetBytes(text)));

    [Fact]
    public void Parses_comma_separated_rows()
    {
        var rows = Parse("a,b,c\n1,2,3\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(["a", "b", "c"], rows[0]);
        Assert.Equal(["1", "2", "3"], rows[1]);
    }

    [Fact]
    public void Detects_semicolon_from_the_header_line()
    {
        // Azərbaycan/Türk Excel-i CSV-ni nöqtəli vergüllə yazır.
        var rows = Parse("role;studentNumber;email\nStudent;20250001;a@b.az\n");

        Assert.Equal(["role", "studentNumber", "email"], rows[0]);
        Assert.Equal(["Student", "20250001", "a@b.az"], rows[1]);
    }

    [Fact]
    public void Keeps_delimiters_inside_quotes()
    {
        var rows = Parse("name,note\n\"Quliyev, Ramin\",\"a;b\"\n");

        Assert.Equal(["Quliyev, Ramin", "a;b"], rows[1]);
    }

    [Fact]
    public void Unescapes_doubled_quotes()
    {
        var rows = Parse("a\n\"He said \"\"hi\"\"\"\n");

        Assert.Equal("He said \"hi\"", rows[1][0]);
    }

    [Fact]
    public void Handles_bom_and_windows_line_endings()
    {
        var rows = Parse("﻿role,email\r\nTeacher,t@u.az\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal("role", rows[0][0]); // BOM başlığın içinə düşməməlidir
        Assert.Equal(["Teacher", "t@u.az"], rows[1]);
    }

    [Fact]
    public void Skips_blank_lines_and_accepts_a_missing_final_newline()
    {
        var rows = Parse("a,b\n\n1,2\n\n3,4");

        Assert.Equal(3, rows.Count);
        Assert.Equal(["3", "4"], rows[2]);
    }

    [Fact]
    public void Trims_whitespace_around_fields()
    {
        var rows = Parse("a , b\n 1 ,2 \n");

        Assert.Equal(["a", "b"], rows[0]);
        Assert.Equal(["1", "2"], rows[1]);
    }

    [Fact]
    public void Empty_input_gives_no_rows()
    {
        Assert.Empty(Parse(""));
    }
}
