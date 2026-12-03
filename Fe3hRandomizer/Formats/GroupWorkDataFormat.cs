using Fe3hRandomizer.Models;
namespace Fe3hRandomizer.Formats;
public sealed class GroupWorkDataFormat
{
 public ValidationResult Validate(GroupWorkDataDocument d){if(d.Bytes.Length!=GroupWorkDataDocument.ExpectedLength)return new([new Diagnostic(DiagnosticSeverity.Error,"GROUP001","Unexpected fixed_groupworkdata.bin length.")]);var e=new ExpandableDataFormat();var x=new List<Diagnostic>();x.AddRange(e.ValidateTable(d.Bytes,0,8,10).Diagnostics);x.AddRange(e.ValidateTable(d.Bytes,2,45,8).Diagnostics);return new(x);}
}
