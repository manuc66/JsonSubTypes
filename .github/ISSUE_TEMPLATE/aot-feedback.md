---
name: AOT generator feedback
about: Report a real-world use case, rough edge or bug in JsonSubTypes.Text.Json.Aot
title: '[AOT] '
labels: ''
assignees: ''

---

Thanks for trying the AOT generator! Feedback from real projects (what worked, what broke, what is missing) helps prioritise it.

### Package versions and target framework

- `JsonSubTypes.Text.Json`:
- `JsonSubTypes.Text.Json.Aot`:
- Target framework / Native AOT or trimming enabled?:

### Minimal hierarchy and usage

```csharp
// Base type, [JsonSubTypesAotConverter] / [KnownSubType] registrations, and how the
// generated converter is added to JsonSerializerOptions.Converters
```

### Expected behavior

<!-- What did you expect the generator or converter to do? -->

### Actual behavior

<!-- Compiler diagnostics (e.g. JSTAOT*, CS*), generated code issues, or runtime results -->

### Context

<!-- Optional: what kind of project/model is this from? Workarounds used? -->
