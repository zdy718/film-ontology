#!/usr/bin/env node
// Generates TypeScript schema definitions from a running Film OS API's /openapi/v1.json (spec §24, §37).
// Usage: node scripts/generate-sdk-types.mjs [openapiUrl]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const url = process.argv[2] ?? process.env.FILMOS_OPENAPI_URL ?? "http://localhost:5080/openapi/v1.json";
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const outPath = path.join(root, "packages", "ontology-sdk", "src", "openapi.generated.ts");

function tsType(schema) {
  if (!schema) return "unknown";
  if (schema.$ref) return schema.$ref.split("/").pop();
  if (Array.isArray(schema.type)) {
    return schema.type.map((t) => tsType({ ...schema, type: t })).join(" | ");
  }
  if (schema.enum) return schema.enum.map((v) => JSON.stringify(v)).join(" | ");
  if (schema.oneOf) return schema.oneOf.map(tsType).join(" | ");
  if (schema.anyOf) return schema.anyOf.map(tsType).join(" | ");
  switch (schema.type) {
    case "string": return "string";
    case "integer":
    case "number": return "number";
    case "boolean": return "boolean";
    case "null": return "null";
    case "array": return `(${tsType(schema.items)})[]`;
    case "object": {
      if (schema.properties) {
        const req = new Set(schema.required ?? []);
        const props = Object.entries(schema.properties).map(([k, v]) => {
          const opt = req.has(k) ? "" : "?";
          return `  ${JSON.stringify(k)}${opt}: ${tsType(v)};`;
        });
        return `{\n${props.join("\n")}\n}`;
      }
      if (schema.additionalProperties && typeof schema.additionalProperties === "object") {
        return `Record<string, ${tsType(schema.additionalProperties)}>`;
      }
      return "Record<string, unknown>";
    }
    default: return "unknown";
  }
}

const res = await fetch(url);
if (!res.ok) {
  console.error(`Failed to fetch OpenAPI document from ${url}: HTTP ${res.status}`);
  process.exit(1);
}
const doc = await res.json();
const schemas = doc.components?.schemas ?? {};
const lines = [
  "// Auto-generated from /openapi/v1.json via `npm run sdk:generate`. Do not edit by hand.",
  "",
];
for (const [name, schema] of Object.entries(schemas).sort(([a], [b]) => a.localeCompare(b))) {
  if (!/^[A-Za-z_][A-Za-z0-9_]*$/.test(name)) continue;
  const body = tsType(schema);
  lines.push(`export type ${name} = ${body};`, "");
}
fs.writeFileSync(outPath, lines.join("\n"), "utf8");
console.log(`Generated ${Object.keys(schemas).length} OpenAPI schemas -> ${path.relative(root, outPath)}`);
