import { readFileSync } from "node:fs";
import { createRequire } from "node:module";

const template = readFileSync(new URL("../../deploy/aws/simfell-reports.yaml", import.meta.url), "utf8").replaceAll("\r\n", "\n");
const nodeRequire = createRequire(import.meta.url);

export const sourceOf = (resource) => {
  const start = template.indexOf(`\n  ${resource}:\n    Type: AWS::Lambda::Function\n`);
  if (start < 0) throw new Error(`The template has no function ${resource}.`);
  const [, indent, block] = /^( +)ZipFile: \|\n((?:\1  .*\n|\n)+)/m.exec(template.slice(start));
  return block.replaceAll(new RegExp(`^${indent}  `, "gm"), "");
};

export const loadHandler = (resource, { modules, env, fetch, log }) => {
  const module = { exports: {} };
  new Function("require", "module", "exports", "process", "fetch", "console", sourceOf(resource))(
    (name) => modules[name] ?? nodeRequire(name),
    module,
    module.exports,
    { env },
    fetch,
    { log },
  );
  return module.exports.handler;
};
