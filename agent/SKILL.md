# ComfyBridge skill

Generates images, videos and other media through the ComfyBridge HTTP API. Templates and their parameters are discovered at runtime; never assume names or inputs.

Setup: `pip install -e ".[dev]"` from `agent/`. Base URL comes from `COMFYBRIDGE_BASE_URL` (default `http://localhost:5176`).

Optional shared endpoint path: pass `ComfyBridgeSkill(endpoint="partner-a")` or set `COMFYBRIDGE_ENDPOINT`. Templates are then listed from `/api/v1/endpoints/{path}/templates` (only the ones shared on it) and run through `/api/v1/endpoints/{path}/{category}/{name}`; uploads, job polling and downloads keep the global `/api/v1/...` URLs. Without a path the old global URLs are used. A 404 through an endpoint (wrong/disabled path, or template not shared) raises `TemplateNotFoundError` and drops the template cache: refresh the list instead of retrying. The path is only a URL segment, not a credential.

```python
from comfybridge_skill import ComfyBridgeSkill
skill = ComfyBridgeSkill()
```

## When to use
The user asks for a generated image, video or other media (text-to-image, image-to-video, upscale, ...).

## Call order
1. `list_categories()` - categories currently available (opaque strings; new ones can appear).
2. `list_templates(category)` - templates with their `inputs` (`{param: type}`).
3. `describe_template(name)` - parameter types and JSON schema.
4. `generate(category, inputs, template=None, hint=None)`.

Always re-discover before generating: templates and mappings change. Use `list_templates(refresh=True)` if results look stale. `generate` itself re-fetches the list.

If `template` is omitted, `find_template` picks one using `hint` (keywords vs name/description), then the highest version. When it cannot choose, `generate` raises `InputValidationError` listing the candidates: pass `template=` or a better `hint`. `find_template(category, hint)` returns `ambiguous: true` plus `candidates` in that case.

## Inputs
- Only keys declared by the template are accepted; at least one is required.
- Omitted inputs use workflow defaults. If one has no default, the server returns 400 naming the missing fields: read the message and add them.
- Types: `string`, `int`, `float`/`double` (values are coerced), `image`, `video`.
- `image` / `video` inputs: pass a local file path (uploaded automatically) or the `comfyFileName` from `upload_image(path_or_bytes)`.

## Results and errors
`generate` returns `{job_id, status, template, category, asset_urls, error_message}`.
- `Completed`: fetch files with `download_output(job_id, asset_index=0, dest_dir=None)`, which returns the saved path.
- `wait=False`: returns immediately with the `job_id`; poll with `get_job(job_id)` (`Pending`, `Running`, `Completed`, `Failed`).
- `JobFailedError`: the message has the server's `error_message`. Adjust inputs (e.g. smaller size) or try another template; do not blindly retry.
- `JobTimeoutError`: the job may still be running. Keep checking with `get_job(job_id)` instead of resubmitting (generate is not retried automatically).
- `InputValidationError` / `TemplateNotFoundError`: the message includes the server body or the accepted fields; fix the call and retry.
- `get_tool_schemas()` returns tool definitions reflecting the current templates.

## Examples
Text to image (names come from discovery):
```python
cat = skill.list_categories()                     # e.g. contains a text-to-image category
tpls = skill.list_templates(cat[0])               # read `inputs` to learn the parameters
res = skill.generate(cat[0], {"prompt": "a red fox in snow"}, template=tpls[0]["name"])
path = skill.download_output(res["job_id"], 0)
```

Image to video:
```python
tpls = skill.list_templates("<image-to-video category from list_categories>")
t = tpls[0]                                       # inspect t["inputs"], e.g. an `image` and a `prompt` field
res = skill.generate(t["category"], {"image": "C:/pics/start.png", "prompt": "slow zoom"}, template=t["name"])
path = skill.download_output(res["job_id"], 0)
```
