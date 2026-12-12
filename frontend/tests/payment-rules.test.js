const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "payment-rules.js"), "utf8");
const context = vm.createContext({});
vm.runInContext(source, context);
const canSubmitPayment = context.paymentRules.canSubmitPayment;

test("payment requires valid contact details and both required consents", () => {
  assert.equal(canSubmitPayment({ termsAccepted: true, dataProcessingAccepted: true, emailValid: true }), true);
});

test("payment remains disabled until terms are accepted", () => {
  assert.equal(canSubmitPayment({ termsAccepted: false, dataProcessingAccepted: true, emailValid: true }), false);
});

test("payment remains disabled until personal data processing is accepted", () => {
  assert.equal(canSubmitPayment({ termsAccepted: true, dataProcessingAccepted: false, emailValid: true }), false);
});

test("payment remains disabled when the ticket email is invalid", () => {
  assert.equal(canSubmitPayment({ termsAccepted: true, dataProcessingAccepted: true, emailValid: false }), false);
});
