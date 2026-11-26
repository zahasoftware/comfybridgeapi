using System.Text.Json.Nodes;
using ComfyBridge.Application.Services;
using ComfyBridge.Domain.Models;
using ComfyBridge.Infrastructure.Ai;
using ComfyBridge.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ComfyBridge.Tests;

public sealed class WorkflowInjectionServiceTests
{
    [Fact]
    public void InjectInputs_AcceptsImageType_AsString()
    {
        var service = new WorkflowInjectionService();
        var template = BuildTemplate("image");
        var inputs = new JsonObject { ["image"] = "uploaded-frame.png" };

        var result = service.InjectInputs(template, inputs);

        var imageValue = result["1"]?["inputs"]?["image"]?.GetValue<string>();
        Assert.Equal("uploaded-frame.png", imageValue);
    }

    [Fact]
    public void InjectInputs_AcceptsFileType_AsString()
    {
        var service = new WorkflowInjectionService();
        var template = BuildTemplate("file");
        var inputs = new JsonObject { ["image"] = "uploaded-frame.png" };

        var result = service.InjectInputs(template, inputs);

        var imageValue = result["1"]?["inputs"]?["image"]?.GetValue<string>();
        Assert.Equal("uploaded-frame.png", imageValue);
    }

    [Fact]
    public void InjectInputs_AcceptsIntegerType_AsLong()
    {
        var service = new WorkflowInjectionService();
        var template = BuildTemplate("int");
        var inputs = new JsonObject { ["image"] = 3_000_000_000L };

        var result = service.InjectInputs(template, inputs);

        var value = result["1"]?["inputs"]?["image"]?.GetValue<long>();
        Assert.Equal(3_000_000_000L, value);
    }

    [Fact]
    public void InjectInputs_AcceptsNumberType_AsLong()
    {
        var service = new WorkflowInjectionService();
        var template = BuildTemplate("number");
        var inputs = new JsonObject { ["image"] = 3_000_000_000L };

        var result = service.InjectInputs(template, inputs);

        var value = result["1"]?["inputs"]?["image"]?.GetValue<long>();
        Assert.Equal(3_000_000_000L, value);
    }

    [Fact]
    public async Task AnalyzeAsync_UsesUploadedFileNameAndGeneratesDescriptionFromWorkflowData()
    {
        var workflowJson = """
        {
          "1": {
            "class_type": "CheckpointLoaderSimple",
            "inputs": {
              "ckpt_name": "flux1-dev.safetensors"
            }
          },
          "2": {
            "class_type": "CLIPTextEncode",
            "inputs": {
              "text": "a cinematic portrait",
              "clip": ["1", 1]
            }
          },
          "3": {
            "class_type": "EmptyLatentImage",
            "inputs": {
              "width": 1024,
              "height": 768,
              "batch_size": 1
            }
          },
          "4": {
            "class_type": "KSampler",
            "inputs": {
              "steps": 20,
              "cfg": 3.5,
              "seed": 42,
              "sampler_name": "euler",
              "scheduler": "simple"
            }
          },
          "5": {
            "class_type": "SaveImage",
            "inputs": {
              "filename_prefix": "flux-out"
            }
          }
        }
        """;

        using var httpClient = new HttpClient();
        var aiClient = new AiWorkflowClient(httpClient, Options.Create(new WorkflowAiOptions { Endpoint = string.Empty }));
        var analyzer = new WorkflowAnalyzerService(aiClient);

        var result = await analyzer.AnalyzeAsync(workflowJson, CancellationToken.None, "C:\\fakepath\\flux_portrait_v1.2.json");

        Assert.Equal("flux_portrait_v1.2", result.Template.Name);
        Assert.Equal("flux_portrait_v1.2:1.0", result.Template.ExampleRequest["template"]?.GetValue<string>());
        Assert.Equal("text2image", result.Template.Category);
        Assert.Contains("Text-to-image (T2I)", result.Template.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("flux1-dev.safetensors", result.Template.Description, StringComparison.OrdinalIgnoreCase);
    }

    private static WorkflowTemplate BuildTemplate(string inputType)
    {
        var workflow = JsonNode.Parse("""
        {
          "1": {
            "class_type": "LoadImage",
            "inputs": {
              "image": "default.png"
            }
          }
        }
        """)!;

        return new WorkflowTemplate
        {
            Name = "i2v-test",
            Version = "1.0",
            Inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = inputType
            },
            Mapping = new Dictionary<string, WorkflowInputMapping>(StringComparer.OrdinalIgnoreCase)
            {
                ["image"] = new WorkflowInputMapping
                {
                    NodeId = "1",
                    Field = "image"
                }
            },
            Workflow = workflow
        };
    }
}
