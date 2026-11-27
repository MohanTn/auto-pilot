using System.Text;
using AutoPilot.Cli.Domain.Prds;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace AutoPilot.Cli.Infrastructure;

/// <summary>Reads a PRD markdown file: YAML front matter for repos and conditions, markdown body for humans and agents.</summary>
public sealed class PrdParser
{
    private static readonly IDeserializer Yaml = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    public Prd Parse(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            throw new AutoPilotException($"PRD not found: {fullPath}");
        }

        var bytes = File.ReadAllBytes(fullPath);
        var text = Encoding.UTF8.GetString(bytes).TrimStart('﻿').Replace("\r\n", "\n");
        if (!text.StartsWith("---\n", StringComparison.Ordinal))
        {
            throw new AutoPilotException($"{fullPath}: PRD must start with YAML front matter ('---')");
        }

        var end = text.IndexOf("\n---", 3, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new AutoPilotException($"{fullPath}: front matter is not closed with '---'");
        }

        var yaml = text[4..(end + 1)];
        var afterFence = text.IndexOf('\n', end + 1);
        var body = afterFence < 0 ? string.Empty : text[(afterFence + 1)..].Trim();

        PrdDto dto;
        try
        {
            dto = Yaml.Deserialize<PrdDto?>(yaml) ?? new PrdDto();
        }
        catch (YamlException ex)
        {
            throw new AutoPilotException($"{fullPath}: invalid front matter: {ex.Message}");
        }

        var baseDir = Path.GetDirectoryName(fullPath) ?? ".";
        var repos = (dto.Repos ?? [])
            .Select(r => new PrdRepo(
                r.Name ?? string.Empty,
                string.IsNullOrWhiteSpace(r.Path) ? string.Empty : PathUtil.Expand(r.Path, baseDir),
                string.IsNullOrWhiteSpace(r.Base) ? "main" : r.Base))
            .ToList();
        var conditions = (dto.Conditions ?? [])
            .Select(c => new Condition(c.Id ?? string.Empty, c.Repo ?? string.Empty, (c.Text ?? string.Empty).Trim(), (c.Check ?? string.Empty).Trim()))
            .ToList();

        return new Prd(
            dto.Id ?? string.Empty,
            dto.Title ?? string.Empty,
            dto.MaxRounds ?? 3,
            repos,
            conditions,
            body,
            fullPath,
            Hashing.Sha256Hex(bytes));
    }

    private sealed class PrdDto
    {
        public string? Id { get; set; }

        public string? Title { get; set; }

        public int? MaxRounds { get; set; }

        public List<RepoDto>? Repos { get; set; }

        public List<ConditionDto>? Conditions { get; set; }
    }

    private sealed class RepoDto
    {
        public string? Name { get; set; }

        public string? Path { get; set; }

        public string? Base { get; set; }
    }

    private sealed class ConditionDto
    {
        public string? Id { get; set; }

        public string? Repo { get; set; }

        public string? Text { get; set; }

        public string? Check { get; set; }
    }
}
