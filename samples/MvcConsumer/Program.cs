using Microsoft.AspNetCore.Mvc;
using Results;

IResults<int> result = ResultsTo.Success(10);
IResults untypedResult = result;

if (result.ToActionResult() is not OkObjectResult { Value: 10 } ||
    untypedResult.ToActionResult() is not ObjectResult { Value: Dictionary<string, object> keys } ||
    !ReferenceEquals(keys, result.Keys) ||
    result.ToActionResult("override") is not OkObjectResult { Value: "override" })
{
    throw new InvalidOperationException("Unexpected MVC result mapping.");
}

Console.WriteLine($"{AppContext.TargetFrameworkName} on .NET {Environment.Version}: all three ToActionResult overloads passed");
