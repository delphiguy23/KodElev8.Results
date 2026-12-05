using Results.Extension;

var result = 10.ToResults()
    .Validate(value => value >= 15, "Value must be less than 15")
    .Then(value => value * 2);

if (!result.IsSuccess() || result.Value != 20)
{
    throw new InvalidOperationException($"Unexpected result ({result.Status}): {result.Value}");
}

Console.WriteLine($"{AppContext.TargetFrameworkName} on .NET {Environment.Version}: {result.Status} ({result.Value})");
