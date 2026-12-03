using Superpower.Display;

namespace FellowshipSim.Core.APL;

public enum AplToken
{
    [Token(Example = "(")] LParen,
    [Token(Example = ")")] RParen,
    [Token(Example = "&")] And,
    [Token(Example = "|")] Or,
    [Token(Example = "!")] Not,
    [Token(Example = "-")] Minus,
    [Token(Example = "+")] Plus,
    [Token(Example = "*")] Star,
    [Token(Example = "%")] Percent,
    [Token(Example = "%%")] DoublePercent,
    [Token(Example = "=")] Equal,
    [Token(Example = "!=")] NotEqual,
    [Token(Example = "<")] Less,
    [Token(Example = "<=")] LessEqual,
    [Token(Example = ">")] Greater,
    [Token(Example = ">=")] GreaterEqual,
    [Token(Example = "+=")] PlusEqual,
    [Token(Example = "/")] Slash,
    [Token(Example = ",")] Comma,
    [Token(Example = ":")] Colon,
    [Token(Category = "number")] Number,
    [Token(Category = "identifier")] Identifier,
}
