using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Tests;

public class JsonParserUnitTests
{
    // Unit tests for the Json Parser
    [Fact]
    public void TestJsonParser_ValidJsonWithNameProperty_ReturnDataNode()
    {
        // Arrange
        var json = "{\"name\":\"Josh\"}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        Assert.Equal("Josh", result.Node?.Children?.FirstOrDefault(n => n.Name == "name")?.Value);
    }

    [Fact]
    public void TestJsonParser_ValidJsonWithArray_ReturnsDataNode()
    {
        // Arrange
        var json = "{\"numbers\":[1,2]}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        var numbersNode = result.Node?.Children?.FirstOrDefault(n => n.Name == "numbers");
        Assert.NotNull(numbersNode);
        Assert.Equal(DataNodeType.Array, numbersNode.NodeType);
        Assert.Equal("1", numbersNode.Children?[0].Value);
        Assert.Equal("2", numbersNode.Children?[1].Value);
    }

    [Fact]
    public void TestJsonParser_ValidJsonWithNumberProperty_ReturnsDataNode()
    {
        // Arrange
        var json = "{\"number\":1.10}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        Assert.Equal("1.10", result.Node?.Children?.FirstOrDefault(n => n.Name == "number")?.Value);
    }

    [Fact]
    public void TestJsonParser_ValidJsonWithObjectNodeAndZeroChildren_ReturnsDataNode()
    {
        // Arrange
        var json = "{\"object\":{}}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        var objectNode = result.Node?.Children?.FirstOrDefault(n => n.Name == "object");
        Assert.NotNull(objectNode);
        Assert.Equal(DataNodeType.Object, objectNode.NodeType);
        Assert.Empty(objectNode.Children);
    }

    [Fact]
    public void TestJsonParser_EmptyString_ReturnsEmptyDataNodeResult()
    {
        // Arrange
        var json = "";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        Assert.Null(result.Node);
        Assert.Null(result.Message);
        Assert.Null(result.LineNumber);
    }

    [Fact]
    public void TestJsonParser_ValidJson_ReturnsDataNode()
    {
        // Arrange
        var json = "{\"name\":\"Josh\",\"age\":42,\"isStudent\":false}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        Assert.Equal("Josh", result.Node?.Children?.FirstOrDefault(n => n.Name == "name")?.Value);
        Assert.Equal("42", result.Node?.Children?.FirstOrDefault(n => n.Name == "age")?.Value);
        Assert.Equal("false", result.Node?.Children?.FirstOrDefault(n => n.Name == "isStudent")?.Value);
    }

    [Fact]
    public void TestJsonParser_EmptyJson_ReturnsEmptyDataNode()
    {
        // Arrange
        var json = "{}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        Assert.Equal(DataNodeType.Object, result.Node?.NodeType);
        Assert.Empty(result.Node?.Children);
    }

    [Fact]
    public void TestJsonParser_NestedJson_ReturnsCorrectStructure()
    {
        // Arrange
        var json = "{\"person\":{\"name\":\"John\",\"age\":30}}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.NotNull(result);
        var personNode = result.Node?.Children?.FirstOrDefault(n => n.Name == "person");
        Assert.NotNull(personNode);
        Assert.Equal(DataNodeType.Object, personNode.NodeType);
        Assert.Equal("John", personNode.Children?.FirstOrDefault(n => n.Name == "name")?.Value);
        Assert.Equal("30", personNode.Children?.FirstOrDefault(n => n.Name == "age")?.Value);
    }

    [Fact]
    public void TestJsonParser_ValidJsonWithNullValue_ReturnsDataNode()
    {
        // Arrange
        var json = "{\"name\":null}";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        var nameNode = result.Node?.Children?.FirstOrDefault(n => n.Name == "name");
        Assert.NotNull(nameNode);
        Assert.Null(nameNode.Value);
        Assert.Equal(DataNodeType.Null, nameNode.NodeType);
    }

    [Fact]
    public void TestJsonParser_InvalidJson_ReturnsErrorMessageAndLineNumber()
    {
        // Arrange
        var json = "{\"name\": }";
        var jsonParser = new JsonParser();
        // Act
        var result = Assert.IsType<TreeResult>(jsonParser.Parse(json));
        // Assert
        Assert.Null(result.Node);
        Assert.NotNull(result.Message);
        Assert.Equal(1, result.LineNumber);
    }
}
