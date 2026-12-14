namespace App.API.Middlewares;

[AttributeUsage(AttributeTargets.Method)]
public sealed class SkipResponseEnvelopeAttribute : Attribute;
