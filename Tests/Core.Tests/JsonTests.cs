using System;
using OPFighter.Core.Data;
using Xunit;

namespace OPFighter.Core.Tests
{
    public class JsonTests
    {
        [Fact]
        public void Parses_objects_arrays_and_values()
        {
            var j = Json.Parse("{ \"a\": 1, \"b\": [true, false, null], \"c\": \"x\\\"y\", \"d\": -42, \"e\": {} }");
            Assert.Equal(1, j["a"].AsInt());
            Assert.Equal(3, j["b"].Count);
            Assert.True(j["b"][0].AsBool());
            Assert.Equal(JsonKind.Null, j["b"][2].Kind);
            Assert.Equal("x\"y", j["c"].AsString());
            Assert.Equal(-42, j["d"].AsInt());
            Assert.Equal(0, j["e"].Count);
            Assert.Equal(7, j.IntOr("missing", 7));
        }

        [Theory]
        [InlineData("{\"a\": 1.5}")]
        [InlineData("{\"a\": 1e3}")]
        [InlineData("{\"a\": 1,}")]
        [InlineData("{\"a\" 1}")]
        [InlineData("{\"a\": 1, \"a\": 2}")]
        [InlineData("[1, 2")]
        [InlineData("{} x")]
        public void Rejects_bad_json_and_fractions(string text)
        {
            Assert.Throws<FormatException>(() => Json.Parse(text));
        }

        [Fact]
        public void Errors_name_the_line()
        {
            var e = Assert.Throws<FormatException>(() => Json.Parse("{\n  \"a\": 2.5\n}"));
            Assert.Contains("line 2", e.Message);
        }

        [Fact]
        public void Missing_field_is_a_clear_error()
        {
            var e = Assert.Throws<FormatException>(() => Json.Parse("{}")["health"]);
            Assert.Contains("health", e.Message);
        }
    }

    public class CharacterDataTests
    {
        [Fact]
        public void Placeholder_character_loads()
        {
            var d = TestData.Placeholder();
            Assert.Equal("placeholder", d.Id);
            Assert.Equal(1000, d.Health);
            Assert.True(d.WalkForward > d.WalkBack);
        }

        [Fact]
        public void Invalid_numbers_are_rejected()
        {
            string bad = TestData.CharacterJson("placeholder").Replace("\"crouchHeight\": 56", "\"crouchHeight\": 500");
            Assert.Throws<FormatException>(() => CharacterData.FromJson(bad));
        }
    }
}
