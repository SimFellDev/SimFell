import assert from "node:assert/strict";
import { beforeEach, test } from "node:test";
import { loadHandler } from "./template-function.mjs";

const BUDGET_TOPIC = "arn:budget";
const FLOOD_TOPIC = "arn:flood";

let apiOpen;
let distribution;
let alarm;
let apiFails;
let handler;

class Command {
  constructor(input) {
    this.input = input;
  }
}
class UpdateApiCommand extends Command {}
class GetDistributionConfigCommand extends Command {}
class UpdateDistributionCommand extends Command {}
class DescribeAlarmsCommand extends Command {}

class ApiGatewayV2Client {
  async send({ input }) {
    if (apiFails) throw new Error("API Gateway failed");
    assert.equal(input.ApiId, "api");
    apiOpen = !input.DisableExecuteApiEndpoint;
  }
}
class CloudFrontClient {
  async send(command) {
    if (command instanceof GetDistributionConfigCommand) return { DistributionConfig: { ...distribution }, ETag: "etag" };
    assert.equal(command.input.IfMatch, "etag");
    distribution = command.input.DistributionConfig;
  }
}
class CloudWatchClient {
  async send({ input }) {
    assert.deepEqual(input.AlarmNames, ["flood-alarm"]);
    return { MetricAlarms: [{ StateValue: alarm }] };
  }
}

const notify = (topic) => handler({ Records: [{ Sns: { TopicArn: topic } }] });
const act = (action) => handler({ action });

beforeEach(() => {
  apiOpen = true;
  distribution = { Enabled: true, Comment: "reports" };
  alarm = "OK";
  apiFails = false;
  handler = loadHandler("SwitchFunction", {
    modules: {
      "@aws-sdk/client-apigatewayv2": { ApiGatewayV2Client, UpdateApiCommand },
      "@aws-sdk/client-cloudfront": { CloudFrontClient, GetDistributionConfigCommand, UpdateDistributionCommand },
      "@aws-sdk/client-cloudwatch": { CloudWatchClient, DescribeAlarmsCommand },
    },
    env: { API_ID: "api", DISTRIBUTION_ID: "distribution", FLOOD_ALARM: "flood-alarm", BUDGET_TOPIC, FLOOD_TOPIC },
    log: () => {},
  });
});

test("the budget switches saving and viewing off until the new month", async () => {
  await notify(BUDGET_TOPIC);
  assert.equal(apiOpen, false);
  assert.deepEqual(distribution, { Enabled: false, Comment: "reports" });
  assert.equal((await act("open-after-flood")).state, "off for the budget");
  assert.equal(apiOpen, false);
  await act("resume-all");
  assert.equal(apiOpen, true);
  assert.equal(distribution.Enabled, true);
});

test("a flood closes the API and leaves reports open", async () => {
  await notify(FLOOD_TOPIC);
  assert.equal(apiOpen, false);
  assert.equal(distribution.Enabled, true);
});

test("the API opens after a flood once its alarm has cleared", async () => {
  await notify(FLOOD_TOPIC);
  alarm = "ALARM";
  await act("open-after-flood");
  assert.equal(apiOpen, false);
  alarm = "OK";
  await act("open-after-flood");
  assert.equal(apiOpen, true);
});

test("a failed part is an error and the other part still switches off", async () => {
  apiFails = true;
  await assert.rejects(notify(BUDGET_TOPIC), /API Gateway failed/);
  assert.equal(distribution.Enabled, false);
});

test("an event with no known action is an error", async () => {
  await assert.rejects(handler({}));
  await assert.rejects(notify("arn:other"));
});
