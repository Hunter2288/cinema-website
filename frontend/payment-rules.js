(function (root) {
  function canSubmitPayment({ termsAccepted, dataProcessingAccepted, emailValid }) {
    return Boolean(termsAccepted && dataProcessingAccepted && emailValid);
  }

  root.paymentRules = { canSubmitPayment };
})(typeof window === "undefined" ? globalThis : window);
