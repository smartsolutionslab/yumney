const { withNativeFederation, share } = require('@angular-architects/native-federation/config');
const { sharedPackages, skipPackages } = require('../../federation.shared');

module.exports = withNativeFederation({
  name: 'shell',
  shared: share(sharedPackages),
  // The host provides every workspace library, also those only a remote imports
  // (tsconfig.app.json compiles them for the same reason). The runtime treats
  // @yumney/shared/* as one unit: if the shell lacks a single library a remote
  // needs, that remote runs on its own copy of all of them, and root services
  // such as ToastService exist twice. scripts/copy-remotes.mjs checks this.
  sharedMappings: [[['@yumney/*'], { includeSecondaries: true }]],
  skip: skipPackages,
});
