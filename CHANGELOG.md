---
last_commit_released: 9631811b0283fe2f75a62faaae0af109f55e7a9b
pre_release: alpha
name: GenPRES
updaters:
  - xml:
      file: Directory.Build.props
      selector: /Project/PropertyGroup/Version
  - regex:
      file: compose.yaml
      pattern: (?<=informedica/genpres:\$\{GENPRES_IMAGE_TAG:-)[^}]*
  - regex:
      file: .env.example
      pattern: (?<=# GENPRES_IMAGE_TAG=).*
---

# Changelog

All notable changes to GenPRES will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 0.1.2-alpha.84 - 2026-12-25

### 🚀 Features

* *(api)* Add the contract of the resource files ([4ea0f15f](https://github.com/informedica/GenPRES/commit/4ea0f15f828f281ab87c6775ca7006aa67937d66))
* *(client)* Upload and restore resource files ([cfb06014](https://github.com/informedica/GenPRES/commit/cfb060145e71736a1bcea5d77a411458a355fc33))
* *(client)* List and restore the resource files ([604d94b0](https://github.com/informedica/GenPRES/commit/604d94b0b5f5a7b57955f58d24c513ac97a89654))
* *(client)* Upload the resource files ([75691cf5](https://github.com/informedica/GenPRES/commit/75691cf571bbc79eb7ad52b7fa8218663f35eb69))
* *(genform)* Check a resource file before use ([bb37a13e](https://github.com/informedica/GenPRES/commit/bb37a13e0e942393adf7efb5d9cf97bc8d0df2c5))
* *(server)* Read uploaded resource files first ([48531551](https://github.com/informedica/GenPRES/commit/485315518a8e68f76f1b9b0a3503cf59b177b34e))
* *(server)* Store uploaded resource files ([afe06555](https://github.com/informedica/GenPRES/commit/afe06555a42f2f7b4f1140924353c5220a2e0bd1))
* *(server)* Receive uploaded resource files ([13e73f45](https://github.com/informedica/GenPRES/commit/13e73f457420e7efb07d4c8a3b90eaf942846d00))

### 🐞 Bug Fixes

* *(client)* Correct the heading of the file column ([89ab01e6](https://github.com/informedica/GenPRES/commit/89ab01e623ec6c5d036c0f2209c70f791826d263))
* *(genform)* Name the missing rules sheet ([362536eb](https://github.com/informedica/GenPRES/commit/362536ebcf74fa235e713d583d3edae7e6f946ee))
* *(server)* Print missing variables in the banner ([e2edf191](https://github.com/informedica/GenPRES/commit/e2edf191ee76db368f74de206904f5ec1b0d52f7))
* *(server)* Check the localization columns ([55df42d6](https://github.com/informedica/GenPRES/commit/55df42d6f9e9b64f5b3139bb631f918636d74be4))
* *(ui)* Restore the space below Prescribe heading ([498dd6b0](https://github.com/informedica/GenPRES/commit/498dd6b0160d5ff1671c9fcefd4c61e7a16aeb9a))
* *(zindex)* Refuse text after a trailing comment ([80b465a8](https://github.com/informedica/GenPRES/commit/80b465a8f3ca5509a1f5527e5397c485243774b8))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1153ea4bbc72da6f98f1400b948122232246ed95..9631811b0283fe2f75a62faaae0af109f55e7a9b)</small></strong>

## 0.1.2-alpha.83 - 2026-12-23

### 🚀 Features

* *(genorder)* Add warnings to the VTGM protocol ([4c6b1b77](https://github.com/informedica/GenPRES/commit/4c6b1b77278b048b258c75e3d0761803c5de0f96))
* *(server)* Print the bed on the pharmacy PDFs ([7ce8101c](https://github.com/informedica/GenPRES/commit/7ce8101cb5891985dca519a082739e35978da712))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/44bdab1897a76599b7be2283ffcfc9dacbc32c2a..1153ea4bbc72da6f98f1400b948122232246ed95)</small></strong>

## 0.1.2-alpha.82 - 2026-12-22

### 🚀 Features

* *(api)* Preview and send pharmacy documents ([b14bf7fc](https://github.com/informedica/GenPRES/commit/b14bf7fc844443d69504efdc41f6173d90a826e9))
* *(client)* Add the pharmacy dialog machine ([7cc1d510](https://github.com/informedica/GenPRES/commit/7cc1d51005bac22c74e9330c8be41a0392126e68))
* *(client)* Connect the pharmacy machine ([bd168be8](https://github.com/informedica/GenPRES/commit/bd168be826273e023684f98bf25b8b6dbd6f731d))
* *(client)* Add the pharmacy dialog ([a9519a09](https://github.com/informedica/GenPRES/commit/a9519a09e4ec207d57a9ea09dce673054721edc7))
* *(genorder)* Add preparation data to scenarios ([76c1b830](https://github.com/informedica/GenPRES/commit/76c1b830e2a2de34f6ba3e8a3a6d380f0e5ee4b0))
* *(genorder)* Add pharmacy document values ([73ce5f0e](https://github.com/informedica/GenPRES/commit/73ce5f0efe4c56f3a4ccb6f730c0fd564c9e6c51))
* *(genorder)* Add the VTGM content of an order plan ([b4b4d12f](https://github.com/informedica/GenPRES/commit/b4b4d12fc656bddfd4f0435e373a4a88836aab91))
* *(genorder)* Add the parenteral overview ([f5f2ff73](https://github.com/informedica/GenPRES/commit/f5f2ff737149342ae80e600711b522c4506cdf44))
* *(genorder)* Add the PICU TPN letter forms ([e00d00ef](https://github.com/informedica/GenPRES/commit/e00d00ef60feedcfe7768b94cd2edc4bfb4e0573))
* *(genorder)* Add the PICU TPN letter content ([92c7a2ae](https://github.com/informedica/GenPRES/commit/92c7a2ae30167dcb723011de910eb9d4cc0cd7a6))
* *(server)* Render a VTGM protocol to a PDF ([de862e49](https://github.com/informedica/GenPRES/commit/de862e49d60801fed50745856c55eacf76036622))
* *(server)* Render the parenteral overview to a PDF ([82439e60](https://github.com/informedica/GenPRES/commit/82439e60527bea57d6424bbdd06c35c0edf50cdd))
* *(server)* Render the PICU TPN letter to a PDF ([4943aef1](https://github.com/informedica/GenPRES/commit/4943aef12ad15c3656ec1e9eef3234ff6dfe1c87))
* *(server)* Send a set of pharmacy documents ([e2905b54](https://github.com/informedica/GenPRES/commit/e2905b54457280cc8d4671fa1d716d423e51a197))
* *(server)* Record the sends to the pharmacy ([ce8296d1](https://github.com/informedica/GenPRES/commit/ce8296d129108e75108e9339877e5503fd74e364))

### 🐞 Bug Fixes

* *(api)* Guard pharmacy sends per tab and set ([b83a1368](https://github.com/informedica/GenPRES/commit/b83a13684c15266a2a44e4360f057ee1d3c56ae5))
* *(genorder)* Convert the dose advice minimum unit ([1656c9d2](https://github.com/informedica/GenPRES/commit/1656c9d2646ad15acf3cb13e68c8ae5c39a98023))
* *(genorder)* Correct VTGM strength unit and rounding ([731e03e5](https://github.com/informedica/GenPRES/commit/731e03e54499139eca87df0d7733997dbc349658))
* *(server)* Make one pharmacy PDF at a time ([bec5ec1b](https://github.com/informedica/GenPRES/commit/bec5ec1b6d588c738fb7f9c36f65876396d14b63))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/41e699630a2555dc3a29295783fe7240afc8f77a..44bdab1897a76599b7be2283ffcfc9dacbc32c2a)</small></strong>

## 0.1.2-alpha.81 - 2026-12-21

### 🚀 Features

* *(api)* Add the session token check ([e6b6438d](https://github.com/informedica/GenPRES/commit/e6b6438d25e5d10deda1a655762ef0fa93e02a5e))
* *(client)* Open carried orders in the order plan ([9b0db087](https://github.com/informedica/GenPRES/commit/9b0db087ce7c9c45675ca2e3bddc2284ba4ab87d))
* *(client)* Add the hand-over machine for carried orders ([90b82967](https://github.com/informedica/GenPRES/commit/90b82967eb8e3ebb0c3490936135df3d3dda1d1a))
* *(client)* Hand unsigned orders over between tabs ([adf6b99d](https://github.com/informedica/GenPRES/commit/adf6b99d94ae264fa392a7ed2bfef7f5c2e78708))

### 🐞 Bug Fixes

* *(client)* Clear the patient when the server ends a Session ([75697221](https://github.com/informedica/GenPRES/commit/7569722135d3cef91833051efbcc6dbaf66ccd43))
* *(client)* Show the order plan until carried orders recalculate ([f6fe0aec](https://github.com/informedica/GenPRES/commit/f6fe0aec12ceaf471ece3c853e4a657fb1df4342))
* *(client)* Decline a hand-over the old tab cannot serve ([d774bb51](https://github.com/informedica/GenPRES/commit/d774bb51a1b2c3d795c9996df77d435be171e285))
* *(client)* Free carried orders when a tab or Session ends ([eecb2881](https://github.com/informedica/GenPRES/commit/eecb2881a8c6fe0cbbf0a026de00746ffd587c80))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/6f9bf35fc489afbf2567fd9c97cd399af2bce075..41e699630a2555dc3a29295783fe7240afc8f77a)</small></strong>

## 0.1.2-alpha.80 - 2026-12-19

### 🐞 Bug Fixes

* *(client)* Write item doses with three digits ([538f6b42](https://github.com/informedica/GenPRES/commit/538f6b4238934a61bc9be4c8c0c1c15ed36387ba))
* *(genorder)* Give continuous orders no median preset ([75202d04](https://github.com/informedica/GenPRES/commit/75202d04f20d07272aef3978b355a9067311c04e))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/925e929ac5d2a3852d41d5591686e4c552e8baf3..6f9bf35fc489afbf2567fd9c97cd399af2bce075)</small></strong>

## 0.1.2-alpha.79 - 2026-12-18

### 🚀 Features

* *(client)* Show the remaining client texts through Terms ([bc85c03f](https://github.com/informedica/GenPRES/commit/bc85c03f4e095b560dde453817f0538bf681067d))
* *(client)* Print the totals by item ([7e8ee8ec](https://github.com/informedica/GenPRES/commit/7e8ee8ec22903b605db2f932234fc505430419fc))
* *(client)* Show the totals view by item ([ce80e6b8](https://github.com/informedica/GenPRES/commit/ce80e6b8823a36311cc35c2faabfda84af6acad9))
* *(client)* Decide the order plan cell values in Client.Core ([55dea829](https://github.com/informedica/GenPRES/commit/55dea8290982c33b6a520a72a64ae2b3c71bd747))
* *(client)* Mark order plan values outside the rules ([fde39195](https://github.com/informedica/GenPRES/commit/fde3919544e66cbbb2e0e711d84b8a54862df9d4))
* *(client)* Mark the preparation in the order plan ([e8d93de5](https://github.com/informedica/GenPRES/commit/e8d93de511babdee0bd4b53ce1769fe7c6d38f23))
* *(client)* Step an item dose and the time in the order view ([6398db19](https://github.com/informedica/GenPRES/commit/6398db1951a6ddbc9774b81006cee3c39eab19c1))
* *(client)* Step the dose in the order plan table ([5e359772](https://github.com/informedica/GenPRES/commit/5e359772d6fa83930c3b89aec77b67cebd38b603))
* *(dataservices)* Add the contracts of the source queries ([31a94b99](https://github.com/informedica/GenPRES/commit/31a94b99706530991f0b58543e2da223ae2e0d9b))
* *(dataservices)* Read the source queries from a file ([12429598](https://github.com/informedica/GenPRES/commit/12429598b06291bb27537ead5bce835f60a214fc))
* *(dataservices)* Run the source queries of the file ([60b3af78](https://github.com/informedica/GenPRES/commit/60b3af7851d4159f4690e56da60bc9024424d6aa))
* *(docker)* Forward the Entra ID keys ([2e317754](https://github.com/informedica/GenPRES/commit/2e317754567e60e7528c329e906a32bb538e81f9))
* *(genform)* Add a nutrition totals script ([71d48d83](https://github.com/informedica/GenPRES/commit/71d48d832e06738b9a8951bd2d2bbab7df0f0a60))
* *(genform)* Read the Item and Label of the Totals rules ([c221e0c9](https://github.com/informedica/GenPRES/commit/c221e0c9640672a4585407a895fda3ea4c4203ca))
* *(genorder)* Calculate the totals of every applying rule ([9d5731f3](https://github.com/informedica/GenPRES/commit/9d5731f38ef570303a18f278dc6be0a6e6c41b6b))
* *(genorder)* Keep the totals as a list of totals ([6d0ce1b1](https://github.com/informedica/GenPRES/commit/6d0ce1b1da022a52e663a53d044fa6f3e8d79170))
* *(server)* Add the pure Entra ID adapter part ([0e9e536d](https://github.com/informedica/GenPRES/commit/0e9e536db03ea221e57dfdea68f471e929745a88))
* *(server)* Add the Entra ID identity port ([900b5cd8](https://github.com/informedica/GenPRES/commit/900b5cd87ccc5acafa4dd8896f4b61d0bea40e02))
* *(server)* Log in through Entra ID at a launch ([24902334](https://github.com/informedica/GenPRES/commit/24902334763c3b3776bfece6a45e230c63a0f012))
* *(ui)* Share the order plan table width and grow its rows ([4a1278d4](https://github.com/informedica/GenPRES/commit/4a1278d44c10bd1a6d0a7896031f70d9e5c24446))
* *(ui)* Show the medication totals on the nutrition page ([a9d63b0a](https://github.com/informedica/GenPRES/commit/a9d63b0a14e659b60f70fd670d4229977b2e7a41))
* *(ui)* Show the route on the emergency list smaller ([27ea654e](https://github.com/informedica/GenPRES/commit/27ea654e264cefcc885a656b77b076648565f044))

### 🐞 Bug Fixes

* Leave out code blocks in the trace matrix ([aecf5ed3](https://github.com/informedica/GenPRES/commit/aecf5ed3d90d8dd953b1a948573350d58869929d))
* *(client)* Show the unit of the rule of a total ([11ff2927](https://github.com/informedica/GenPRES/commit/11ff2927adbbc21e38e37e406d2e63dc14211011))
* *(client)* Format numbers in the language of the user ([8debb705](https://github.com/informedica/GenPRES/commit/8debb705906cde438fc41edd50333300505edbde))
* *(client)* Mark an item dose rate in the order plan ([9bd59cdd](https://github.com/informedica/GenPRES/commit/9bd59cdd3102b1bfbc752410df6bc898fec76ba4))
* *(client)* Show an order value on its increment in full ([2bb25429](https://github.com/informedica/GenPRES/commit/2bb25429320bec9d991633efe588a33a8accddd6))
* *(client)* Choose a typed list option with Enter ([514d9a57](https://github.com/informedica/GenPRES/commit/514d9a571cf88311fc1ea12cec4bda66ec40c7a5))
* *(client)* Choose the preparation before the rate ([1235ad0e](https://github.com/informedica/GenPRES/commit/1235ad0ed3dc2512ea4613ed0ff8c949f80a4b8b))
* *(client)* Close the rate list while the preparation is open ([d7f9e489](https://github.com/informedica/GenPRES/commit/d7f9e48943f9c5d57a0137ec2537f2aca518f01c))
* *(client)* Keep open preparations off the order plan ([0d129a4b](https://github.com/informedica/GenPRES/commit/0d129a4b262561ee2abc4d78425fd60f1b0e443b))
* *(client)* Hide preparation notice while dose rate open ([a70bd324](https://github.com/informedica/GenPRES/commit/a70bd32468a0736f1c57c02d28e851c065ce85df))
* *(client)* Check item dose rate only when continuous ([2f311d1c](https://github.com/informedica/GenPRES/commit/2f311d1cea3118b351b7454dd726a8e99eaa7e0f))
* *(dataservices)* Skip strings and comments in the query check ([29289c61](https://github.com/informedica/GenPRES/commit/29289c6100edec99b63670ae87c4ddb8fa2a3ebf))
* *(dataservices)* Keep the text of a query as written ([493f3459](https://github.com/informedica/GenPRES/commit/493f34599344f0d3f6631b4b539b7f56ff680ceb))
* *(genorder)* Preset orders with two components ([4d84eafb](https://github.com/informedica/GenPRES/commit/4d84eafb3a9698ca64acf2c5f116841b82f99f3b))
* *(genorder)* Keep the rate while the dose is a list ([b779c3b0](https://github.com/informedica/GenPRES/commit/b779c3b022854b200bb24934096508e4771e5b63))
* *(server)* Pass the language in the replay script ([5194e579](https://github.com/informedica/GenPRES/commit/5194e579a91ed02b6d511f496c344b8014be4dc0))
* *(ui)* Let a long order plan value wrap in its column ([fc3a5b20](https://github.com/informedica/GenPRES/commit/fc3a5b20643e62997a0e415975150b380c3960ef))
* *(ui)* Let the density set the order plan row height ([a7d14249](https://github.com/informedica/GenPRES/commit/a7d14249ef1e1efbba86cc5b924b5e36c61c9691))
* *(ui)* Keep numbers whole in a narrow order plan column ([760c0b80](https://github.com/informedica/GenPRES/commit/760c0b80064c79c0a1b659a293a75ff282cc543e))
* *(ui)* Name a card checkbox after one field ([6bc4c9fe](https://github.com/informedica/GenPRES/commit/6bc4c9fe4be5d6bea7e6d68989a630d4468fba2b))
* *(ui)* Keep the width of a resized grid column ([fb65fd47](https://github.com/informedica/GenPRES/commit/fb65fd47fe59ae1eae21fece8be9aa3deae1d4a3))
* *(ui)* Open the step popper of a card above the cell ([4f797353](https://github.com/informedica/GenPRES/commit/4f7973537c574529ee94690be50676036f4c8949))
* *(ui)* Line up the intake slider with the fields ([974c82a3](https://github.com/informedica/GenPRES/commit/974c82a321218a95e70ee48cde8c9d88b4b9382d))
* *(ui)* Line up the rows of the totals cards ([50884032](https://github.com/informedica/GenPRES/commit/50884032b8d2f6d68bff220cdf3d491bce5c4725))
* *(ui)* Line up filter row fields at the bottom ([b25e91a8](https://github.com/informedica/GenPRES/commit/b25e91a887fec87d26c004fb5061e78ed11476e8))

### ⚡ Performance Improvements

* *(client)* Load the lists once per patient data ([93efb177](https://github.com/informedica/GenPRES/commit/93efb177412a80a795e2a8a8cddf32e526df2765))
* *(client)* Restart side menu on language only ([c7c5f28b](https://github.com/informedica/GenPRES/commit/c7c5f28b88d542f15531ea14f1c0e0088b2f5529))
* *(client)* Memoize the shell views ([35605890](https://github.com/informedica/GenPRES/commit/356058907ccfaa034ad0ad8fde452b7f1953eee7))
* *(client)* One inert layer over the busy shell ([59914652](https://github.com/informedica/GenPRES/commit/59914652f1166bea942ee4db83f191cfbe94e424))
* *(client)* Give the data grid equal props ([5e93a579](https://github.com/informedica/GenPRES/commit/5e93a579e397d9aad57e8e8c731eb558197cbdf8))
* *(client)* Memoize the prescribe and plan pages ([f87f8400](https://github.com/informedica/GenPRES/commit/f87f840049d713fbdc203956e9f94ec186f03e42))
* *(client)* Restart order dialog only per order ([a159d1da](https://github.com/informedica/GenPRES/commit/a159d1da93b87c70821ff85fc91ebe30afa9aa85))
* *(client)* Switch pages in a transition ([4874df50](https://github.com/informedica/GenPRES/commit/4874df50ab2af64bce943dd682f82619a9faaf5d))
* *(client)* Disable only the Order Plan page on a count ([85af4e6d](https://github.com/informedica/GenPRES/commit/85af4e6d70f48458369a4b717aee6f778b506694))
* *(client)* Let nutrition controls wait for a count ([0382f315](https://github.com/informedica/GenPRES/commit/0382f3158ebf2828609e5e763f7815a95a2458f2))
* *(client)* Memoize the nutrition page ([769ab52c](https://github.com/informedica/GenPRES/commit/769ab52c8ba55fafb0f09a5196a0013c8ffbe19d))
* *(client)* Render only the order dialog on a step ([30cc9b9c](https://github.com/informedica/GenPRES/commit/30cc9b9ca935ed111f0c5e418c4e664a89985488))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/0f926a8cfde38b0a52bc6674b20371809c64a3be..925e929ac5d2a3852d41d5591686e4c552e8baf3)</small></strong>

## 0.1.2-alpha.78 - 2026-12-15

### 🐞 Bug Fixes

* *(client)* Keep a continuous feeding on one row ([129b5564](https://github.com/informedica/GenPRES/commit/129b55640938d82651fc153451a8f4992a9fad11))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/490bc29617e5d0d80b98a074d5cdf075866ccc51..0f926a8cfde38b0a52bc6674b20371809c64a3be)</small></strong>

## 0.1.2-alpha.77 - 2026-12-15

### 🚀 Features

* *(dataservices)* Map the source patient record to a patient ([7faa5837](https://github.com/informedica/GenPRES/commit/7faa5837bd8e1e88e8ed3702cbe7c8ae229ccf84))
* *(dataservices)* Read the patient from the source ([540d0bbb](https://github.com/informedica/GenPRES/commit/540d0bbbd10d1a3de9f8545b91c09beae5319c12))
* *(dataservices)* Look up the user and the active patient ([726c326e](https://github.com/informedica/GenPRES/commit/726c326eb553dcad9f177994da0dfb5cfa46661f))
* *(docker)* Add a PostgreSQL service to Docker Compose ([2b839208](https://github.com/informedica/GenPRES/commit/2b839208f6deb5296f377114f361472a2e022627))
* *(server)* Reset the SQLite store schema ([2d3d6222](https://github.com/informedica/GenPRES/commit/2d3d62227ada18a7c1d707e0150a6e6f4dbbf024))
* *(server)* Add the PostgreSQL schema and engine ([ad2accba](https://github.com/informedica/GenPRES/commit/ad2accba20c2aade53600aceffd0964fb79b82db))
* *(server)* Run the session store on either engine ([92a2fa9a](https://github.com/informedica/GenPRES/commit/92a2fa9a65a652a06462aa957b20473ed8646992))
* *(server)* Run the production store on PostgreSQL ([7e11756f](https://github.com/informedica/GenPRES/commit/7e11756fd00bc6c0ebe828f080f461503459eaf1))
* *(server)* Read the EHR patient from the hospital source ([07d60b69](https://github.com/informedica/GenPRES/commit/07d60b696b8b2b96fc77d3f68cd72b55809570b2))
* *(server)* Look up the user in the hospital source ([4ed0d143](https://github.com/informedica/GenPRES/commit/4ed0d14365857cb722d383a9f0fb5e75fa2f06a3))

### 🐞 Bug Fixes

* *(client)* Let the rate of a continuous feeding step ([152c22e6](https://github.com/informedica/GenPRES/commit/152c22e6dfb349e8921883f93eb0999951fc3811))
* *(client)* Stack the continuous feeding row at its width ([efb141d8](https://github.com/informedica/GenPRES/commit/efb141d81d1588b894f8c8419012b8951067496b))
* *(dataservices)* Reject future birth dates and unknown units ([08ec9842](https://github.com/informedica/GenPRES/commit/08ec98424198e9c3ff756ff932d6819b01de55bf))
* *(dataservices)* Skip junk signals, cancel reads at the limit ([0cc240f2](https://github.com/informedica/GenPRES/commit/0cc240f275670436d90752009ae87f412b61761a))
* *(dataservices)* Leave out excluded users from active patient ([bd197835](https://github.com/informedica/GenPRES/commit/bd197835481b8e81334ccadd46cbaa893252dc6c))
* *(docker)* Keep the database on a share reset ([fe5470cd](https://github.com/informedica/GenPRES/commit/fe5470cd5ee94e8e52d8c68747dc37fa2b38b9d1))
* *(server)* Release the migration lock on a pooled connection ([e5321f46](https://github.com/informedica/GenPRES/commit/e5321f4668b4c97e8c2957a12b6e47cb4a8d6671))
* *(server)* Refuse an unknown engine without a store ([2bd2a510](https://github.com/informedica/GenPRES/commit/2bd2a510a793007a7ad24b151862e7f9e0b8428d))
* *(server)* Check a callback's launch at one time ([3fce5c16](https://github.com/informedica/GenPRES/commit/3fce5c16f32fe4c441a7f86a7912edc55f46348b))
* *(server)* Read outside the session gate ([013d915b](https://github.com/informedica/GenPRES/commit/013d915b8597a1234372f9ca934f0d5b16db2027))
* *(server)* Share duplicate callbacks, keep store failures ([d5e58872](https://github.com/informedica/GenPRES/commit/d5e588721b3ee5399a7a54eed12bde49ee9c9899))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/834ca6aa51b46dcfde3b224c7629960131b07ed0..490bc29617e5d0d80b98a074d5cdf075866ccc51)</small></strong>

## 0.1.2-alpha.76 - 2026-12-14

### 🚀 Features

* *(client)* Add the scenario notice terms and policy ([11fba226](https://github.com/informedica/GenPRES/commit/11fba226f17eff9d240e9ed14a1c9504895ceb96))
* *(server)* Send the order notices as cases, word them in the client ([332d879a](https://github.com/informedica/GenPRES/commit/332d879ad0cef545e6dd4a7d2f8f4faed455f8a5))
* *(server)* Answer an order plan refusal as a case ([1b84646f](https://github.com/informedica/GenPRES/commit/1b84646fa7030a5e59fea010eda752920254259a))
* *(server)* Read the cache, rules and help from a share ([b467c015](https://github.com/informedica/GenPRES/commit/b467c015869f5d3f8412d48ce50e25eaacb433dc))
* *(server)* Read the localization from the share ([3903e2b2](https://github.com/informedica/GenPRES/commit/3903e2b2d4a3f9845b41bc4ce560f9c5f0cf0319))

### 🐞 Bug Fixes

* *(genform)* Warn about a fixed administration time ([c4d4c33c](https://github.com/informedica/GenPRES/commit/c4d4c33ce953af4996343bff91d84ab231c60e05))
* *(genform)* Warn about a substance dose outside the preparation ([11efc966](https://github.com/informedica/GenPRES/commit/11efc9662a916c29a69662d57457e529ed1da0c9))
* *(genorder)* Leave out substances of a dose in applications ([3bb1c5be](https://github.com/informedica/GenPRES/commit/3bb1c5be1eeba2deddd5049734d3b9ad5e0c1b5b))
* *(genorder)* Print the dose rule range of one component ([09bd8bcf](https://github.com/informedica/GenPRES/commit/09bd8bcf521a3326f9b43f8026eb9fdbcbc76ce6))
* *(genorder)* Keep item doses in the dose rule unit ([3f72df3a](https://github.com/informedica/GenPRES/commit/3f72df3ad01e55da99cee1e7eda71e9ad7dbca1c))
* *(github)* Restore Build.fsproj before listing vulnerable packages ([3147caf2](https://github.com/informedica/GenPRES/commit/3147caf27a37bf0856174fedc0c679b2c2672629))
* *(server)* Refuse a share file the server cannot read ([9c102a5c](https://github.com/informedica/GenPRES/commit/9c102a5c396796bada842e3f708da4d878512ddf))

### ⚡ Performance Improvements

* *(zform)* Speed up the G-Standaard dose rule lookup ([bf27bd7c](https://github.com/informedica/GenPRES/commit/bf27bd7c3b645cbe990588878b6f950d57539438))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/a3e96d825b3e3d60614072a8842037f7e34083b4..834ca6aa51b46dcfde3b224c7629960131b07ed0)</small></strong>

## 0.1.2-alpha.75 - 2026-12-13

### 🚀 Features

* *(client)* Change a TPN composition below a full dose ([eb1e0fbc](https://github.com/informedica/GenPRES/commit/eb1e0fbc5f86237e42ef1d40eb6648fec62a2b82))
* *(genform)* Add the structure of a formulary message ([ddf6bdae](https://github.com/informedica/GenPRES/commit/ddf6bdae8877535b9b2d035d3fbc74322a451e88))
* *(genform)* Give every formulary message a kind and subject ([0e14f80c](https://github.com/informedica/GenPRES/commit/0e14f80c4643d60dc17743d0c819ea63d901cecc))
* *(genform)* Write resource load messages grouped ([03aecfa6](https://github.com/informedica/GenPRES/commit/03aecfa62372ce2559e6cfad271c0e26ab9cf97d))
* *(genform)* Name both rules in overlap warnings ([659d98c0](https://github.com/informedica/GenPRES/commit/659d98c07b03a51d4f277954e0dfbe5cc5b0da94))
* *(ui)* Connect enteral supplements to their feeding ([bc201ae0](https://github.com/informedica/GenPRES/commit/bc201ae04138b97d85592f79280de764371cf28b))
* *(ui)* Move the TPN dose share into a popup ([7f88e089](https://github.com/informedica/GenPRES/commit/7f88e089245c4038f00f9640e30634c48919d327))

### 🐞 Bug Fixes

* *(deploy)* Keep the log files on a mounted volume ([15c294b2](https://github.com/informedica/GenPRES/commit/15c294b21efb097d0f4c8781318d9ba18eb33582))
* *(deps)* Update System.Text.Json to 10.0.16 ([8e8b38cb](https://github.com/informedica/GenPRES/commit/8e8b38cb25683141d92e88aba986ae6c2da9e0fb))
* *(genform)* Name the dose rule in two rule warnings ([55407469](https://github.com/informedica/GenPRES/commit/554074691da7a61c9e9b40e7ada343d62ca27c54))
* *(genform)* Match form routes by distinct form unit ([cf4aab1e](https://github.com/informedica/GenPRES/commit/cf4aab1e3e115981cf146a9a68071fb0fb960531))
* *(genform)* Check rule set components by route ([bd27d806](https://github.com/informedica/GenPRES/commit/bd27d8068127e87984fbf42be45131419d1446c9))
* *(genform)* Match rule set products by exact name ([3d1b8eb7](https://github.com/informedica/GenPRES/commit/3d1b8eb7fc3fb4b64a10a6f400099e063a5e2bf8))
* *(genorder)* Calculate supplement percentage per dose ([19d6966c](https://github.com/informedica/GenPRES/commit/19d6966cfee48a5e19ada40a7f8149cabcb68214))
* *(genorder)* Give no percentage for a non-volume feeding ([7c2a5ac4](https://github.com/informedica/GenPRES/commit/7c2a5ac4df08e8db1d75b1d4657eaa0c0f63c994))
* *(genorder)* Keep the time in range on a dose or rate step ([ad8b7ef5](https://github.com/informedica/GenPRES/commit/ad8b7ef539ff251c73c070c767a2087160a3dfbb))
* *(genorder)* Say why a dose rate step is refused ([53510b58](https://github.com/informedica/GenPRES/commit/53510b58da94a39ef0d0a5b51b1a5a767268f244))
* *(genorder)* Keep the dose share on a component step ([8c9c2fa8](https://github.com/informedica/GenPRES/commit/8c9c2fa8716b4ab923008115a121424dc9fd3fd9))
* *(genorder)* Keep the dose share past one administration ([ceacdbd6](https://github.com/informedica/GenPRES/commit/ceacdbd63b6cb2659af1324d2548fbb141110602))
* *(genorder)* Set the dose again after a diluent choice ([f3850859](https://github.com/informedica/GenPRES/commit/f3850859dba586ef018958df72e7206de5a27e66))
* *(server)* Log a mail that could not be sent ([8b238f1a](https://github.com/informedica/GenPRES/commit/8b238f1a8f849c75b41adcf88be5e0fc91627c9e))
* *(ui)* Keep the connector clear of a supplement notice ([501ec9df](https://github.com/informedica/GenPRES/commit/501ec9dfd1c4c71d0af10824023b1ac7331d243f))
* *(ui)* Close the dose share popup after a cancelled touch ([c684c1ec](https://github.com/informedica/GenPRES/commit/c684c1ec47e8ffe6ebea3e75ce9ac54ccd512ccc))
* *(ui)* Keep the totals cards within the page ([c399bd43](https://github.com/informedica/GenPRES/commit/c399bd4326f5bac8870cc8941095af62f243a001))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/43fdc46ad0dcdfe22e585629d868fec98ef8a323..a3e96d825b3e3d60614072a8842037f7e34083b4)</small></strong>

## 0.1.2-alpha.74 - 2026-12-12

### 🐞 Bug Fixes

* *(genorder)* Make the large step ten times the small step ([24056a3f](https://github.com/informedica/GenPRES/commit/24056a3f7fc4cf9c9722ca2d072e26d062a50a9c))
* *(genorder)* Cap the large step at ten times the small ([808e9bd4](https://github.com/informedica/GenPRES/commit/808e9bd47b83347c5e90ccb7d87cb2b9a23b1f65))
* *(ui)* Fold the preparation when nothing is left to pick ([67b29e4a](https://github.com/informedica/GenPRES/commit/67b29e4a6680afeccb8a02fb3069f95995813879))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/55b066e769cc82c1b1562aa12d03f6a3d93b1f4f..43fdc46ad0dcdfe22e585629d868fec98ef8a323)</small></strong>

## 0.1.2-alpha.73 - 2026-12-11

### 🚀 Features

* *(genorder)* Show the feeding percentage of a supplement ([ab26525a](https://github.com/informedica/GenPRES/commit/ab26525a3edd282c0dc88d4b21587b7a8e6be2e8))
* *(ui)* Group the totals by kind, macronutrients first ([4d11ae89](https://github.com/informedica/GenPRES/commit/4d11ae89802547295d2deccfc651d51096bdd3ed))
* *(ui)* Open the plan value chip popup on hover ([f898e56f](https://github.com/informedica/GenPRES/commit/f898e56fecadccdf292e62e5048c6c58a4883faf))
* *(ui)* Fold the preparation until the dose is solved ([3d920d67](https://github.com/informedica/GenPRES/commit/3d920d678f391bec26aceead571a10ec1fac9317))

### 🐞 Bug Fixes

* *(genorder)* Give continuous supplements a percentage ([da3413ca](https://github.com/informedica/GenPRES/commit/da3413cadbc669bf51be277d7909a0a745b8a627))
* *(ui)* Keep the preparation folded while a field shows a range ([782742a1](https://github.com/informedica/GenPRES/commit/782742a185c570da4dc8f8cab30be33bd0b4d381))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/c6ee9151b6c42c371af5e371d188db4ca830284e..55b066e769cc82c1b1562aa12d03f6a3d93b1f4f)</small></strong>

## 0.1.2-alpha.72 - 2026-12-09

### 🐞 Bug Fixes

* *(genform)* Refuse renal rules with invalid ranges ([521a6983](https://github.com/informedica/GenPRES/commit/521a698393e7b17eabb6bfc73bb9258a0cf5caf2))
* *(genform)* Check renal rule ranges on every row ([bbdc5661](https://github.com/informedica/GenPRES/commit/bbdc56611f60b15571618e87d7b8f972344ad3d0))
* *(genform)* Refuse solution rules with invalid ranges ([21076015](https://github.com/informedica/GenPRES/commit/21076015ae721eecded48adc96447e50e9bbbbcf))
* *(genform)* Match rule departments and locations ignoring case ([8ec52021](https://github.com/informedica/GenPRES/commit/8ec52021efe84e788701ec8ba47c9ef59775b8d8))
* *(genform)* Refuse form routes with invalid ranges ([78a816e7](https://github.com/informedica/GenPRES/commit/78a816e7e648b2346b74c87f3aab1dea57d8bd2d))
* *(genorder)* Leave out the value 0 in setValues ([ed88767e](https://github.com/informedica/GenPRES/commit/ed88767e021d754c0672f775769700503e91b634))
* *(genorder)* Keep per-concentration logs apart ([43c7df3f](https://github.com/informedica/GenPRES/commit/43c7df3fa1bb3b57462c3789a77e5037159b818a))
* *(gensolver)* Check a range against a value set ([a6e60936](https://github.com/informedica/GenPRES/commit/a6e60936547cb962e89ee77c95ba19b5ff01a855))
* *(gensolver)* Handle a value set of only 0 in calc ([16fe7c50](https://github.com/informedica/GenPRES/commit/16fe7c507b6b4e44087447154d3b2fa709c8be17))
* *(gensolver)* Handle a divisor 0 in a value set ([8620a682](https://github.com/informedica/GenPRES/commit/8620a6828294c8f0eaeda5adc44a2105fcc3baa0))
* *(gensolver)* Refuse a divisor of only 0 in ZeroUnit ([e95af975](https://github.com/informedica/GenPRES/commit/e95af975ee8a26c3047d4a516d973dbf98d61caf))
* *(gensolver)* Drop increment priority in min/max sort ([4d4ec7e1](https://github.com/informedica/GenPRES/commit/4d4ec7e1155245ae50e137c82f69524ac8dfd30c))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/2e4190e465c1862a9c64f8319284291c0ca8267d..c6ee9151b6c42c371af5e371d188db4ca830284e)</small></strong>

## 0.1.2-alpha.71 - 2026-12-08

### 🚀 Features

* *(ui)* Show the nutrition panels as rounded cards ([b664890d](https://github.com/informedica/GenPRES/commit/b664890d6a74217865640d41e4eaa921393ced75))

### 🐞 Bug Fixes

* *(genform)* Report the slow resource load times ([7bb051ba](https://github.com/informedica/GenPRES/commit/7bb051bacdd0f7cbd3123284144040e22796dd85))
* *(genorder)* Offer only values a complete order reaches ([ca0fa482](https://github.com/informedica/GenPRES/commit/ca0fa482c8818cb4638482c209becc3fdc90b274))
* *(genorder)* Drop orderable quantities no order reaches ([effb6794](https://github.com/informedica/GenPRES/commit/effb6794d460f63d40e7a010ade82891d3b03d89))
* *(genorder)* Show a value set with 0 as its values ([bbc055c7](https://github.com/informedica/GenPRES/commit/bbc055c7c8cca721b4340e2593c8cbd56c6a1332))
* *(gensolver)* Keep every sum of two increments ([c8f4660f](https://github.com/informedica/GenPRES/commit/c8f4660f9e4f9a6e59f40f380bda0daf17b0883c))
* *(gensolver)* Keep negative values out of a value range ([acdfeab4](https://github.com/informedica/GenPRES/commit/acdfeab4a2748cf29db835a16391bb837761bb01))
* *(gensolver)* Start a range without a minimum at 0 ([1316ccfc](https://github.com/informedica/GenPRES/commit/1316ccfc07e09479a3e16302e0a60f99e08424d0))
* *(gensolver)* Reject negative values in the non-negative range ([7a486539](https://github.com/informedica/GenPRES/commit/7a48653905a3a22c96dad11c08580b439bef3273))
* *(gensolver)* Refuse a negative maximum ([5cf0607b](https://github.com/informedica/GenPRES/commit/5cf0607b0d3c6105dc50d398b3f77167783d86de))
* *(gensolver)* Check increment in the subset check ([5299c99c](https://github.com/informedica/GenPRES/commit/5299c99c80da5da50d0b43fba5a23f6e8721ef0d))
* *(server)* Lay out the start-up and load console output ([70043944](https://github.com/informedica/GenPRES/commit/700439440865bb4269238bfc54683f7cd6091182))
* *(ui)* Hide the dose field of a flush in Lines ([39d636e1](https://github.com/informedica/GenPRES/commit/39d636e1f02b9eee5d1b0d7b44786059c2a17501))
* *(ui)* Close the outline of a stacked card ([8f1b5431](https://github.com/informedica/GenPRES/commit/8f1b54313eda35ef77f2f76ffad05628990f5afc))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/c173d19fc0f005c778fb3dc0636da675800ce9e6..2e4190e465c1862a9c64f8319284291c0ca8267d)</small></strong>

## 0.1.2-alpha.70 - 2026-12-07

### 🚀 Features

* *(client)* Add the help page with its introduction ([36b39ca4](https://github.com/informedica/GenPRES/commit/36b39ca43a23805200cd279a6d5f7b3b5a284594))
* *(client)* Show the symbols and contacts on the help page ([06d54692](https://github.com/informedica/GenPRES/commit/06d5469242421b8a68bea2af19eba0a19cf1dea2))
* *(client)* Add the question search to the help page ([20522e74](https://github.com/informedica/GenPRES/commit/20522e74fe43524ca8e7756f5ee2e472e46e3fdf))
* *(client)* Add the question categories to the help page ([e8a78c25](https://github.com/informedica/GenPRES/commit/e8a78c254f77fef22d00bd3e70d793172a242258))
* *(client)* Add the need help cards to the help page ([15a88c91](https://github.com/informedica/GenPRES/commit/15a88c914122cec6e452cd9ee713a0db9c349ce9))
* *(server)* Send the help settings per location ([a4f8ac32](https://github.com/informedica/GenPRES/commit/a4f8ac3255200e801eb535b33ed7f8a9b5f60da1))
* *(ui)* Show icons for the volume, energy and macronutrient totals ([33e8ee4a](https://github.com/informedica/GenPRES/commit/33e8ee4a42140b0d388a3cdd798f1fefe1b24c6b))

### 🐞 Bug Fixes

* *(client)* Swap the warning and caution help texts ([83be9b41](https://github.com/informedica/GenPRES/commit/83be9b4180c01db31e3b85b0672d524bcb992ca5))
* *(client)* Show a visible busy layer over a loading page ([7d6b8e1d](https://github.com/informedica/GenPRES/commit/7d6b8e1db8b64ac2b86d0f311e77f7cca7e12aad))
* *(client)* Show the busy layer on a closed section ([c04efcb8](https://github.com/informedica/GenPRES/commit/c04efcb807e2c142584adb0703a78e009a01e544))
* *(client)* Keep section summaries at full width ([44f16db3](https://github.com/informedica/GenPRES/commit/44f16db3feec2612ee5382675bf238865d446bf2))
* *(gensolver)* Skip overflow checks for a value set ([cca32d2a](https://github.com/informedica/GenPRES/commit/cca32d2ad960b94eb6735a1d24ea7af87423aa50))
* *(server)* Keep starting when the help file cannot be read ([fbe20431](https://github.com/informedica/GenPRES/commit/fbe20431ff48fcf80e911f7fcd36fc1d65f13b84))

### ⚡ Performance Improvements

* *(gensolver)* Sort the solver queue only when needed ([4f1dcecb](https://github.com/informedica/GenPRES/commit/4f1dcecb0c4b2283083b33c3d9bca5b0952dcca9))
* *(gensolver)* Skip recalculating a changed variable ([78ea234d](https://github.com/informedica/GenPRES/commit/78ea234d263734c8050d6573a339b21b3855e340))
* *(gensolver)* Skip applying a range that cannot restrict ([a43d46cb](https://github.com/informedica/GenPRES/commit/a43d46cb5db5ac38eccf235ae40f987f16c0f791))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/b7717a2bbfe93127f8b32e8c204e5388acb46317..c173d19fc0f005c778fb3dc0636da675800ce9e6)</small></strong>

## 0.1.2-alpha.69 - 2026-12-04

### 🚀 Features

* *(client)* Warn about a weight or height outside the range ([b49eae28](https://github.com/informedica/GenPRES/commit/b49eae28143edba3b2c0346dda788d5a0c9cf7bf))
* *(gencore)* Compare a value with the estimated range ([2d2258d6](https://github.com/informedica/GenPRES/commit/2d2258d6e874f423b03354a85fdbfa50f0777bdf))
* *(server)* Send a weight or height outside the range ([73d2f16f](https://github.com/informedica/GenPRES/commit/73d2f16f905d147b2b6f7176ee4a6ebf1ff6667e))

### 🐞 Bug Fixes

* *(client)* Load no fonts or styles from outside the server ([28e2fa80](https://github.com/informedica/GenPRES/commit/28e2fa807228073d1f34ec2a30583473dcd9ddb4))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/7abe6738056bade8d010a33fed913a5b257ab845..b7717a2bbfe93127f8b32e8c204e5388acb46317)</small></strong>

## 0.1.2-alpha.68 - 2026-12-04

### 🚀 Features

* *(client)* Load the totals of each nutrition part ([dfa352f5](https://github.com/informedica/GenPRES/commit/dfa352f5206a188cf9541be1e02fb49453d43b11))
* *(client)* Prescribe the completed nutrition orders ([5a3b5209](https://github.com/informedica/GenPRES/commit/5a3b52097420bc4c414d02799444a0110f8147e5))
* *(genform)* Add Formulary routes to G-Standaard products ([7fd1934b](https://github.com/informedica/GenPRES/commit/7fd1934b2e39076633e6bf59132407a71030c1d4))
* *(genform)* Keep a dose rule only when its dose is determined ([40c9d509](https://github.com/informedica/GenPRES/commit/40c9d50929931a0689b89fd116074879cca982b8))
* *(genform)* Add the flush nutrition categories ([90263870](https://github.com/informedica/GenPRES/commit/902638707daa985bbc2c5a44a36239b40cabd11b))
* *(genorder)* Show the totals in two significant digits ([65a6d326](https://github.com/informedica/GenPRES/commit/65a6d3267a4d590d52cfbe29768e50b69eae78be))
* *(ui)* Add the Lines section with flush orders ([fb49898a](https://github.com/informedica/GenPRES/commit/fb49898a25a6eefe025ef6e32f6e18b9ccd335ae))
* *(ui)* Show the nutrition page as enteral and parenteral ([a4c9c048](https://github.com/informedica/GenPRES/commit/a4c9c048e3ad934e811cb70800365cc13c9ad221))
* *(ui)* Stick the nutrition headings to the top ([6fe62f08](https://github.com/informedica/GenPRES/commit/6fe62f08236ee6e2e82c9d17ad6defc71e34df8d))
* *(ui)* Show the daily totals in the nutrition bars ([6ef45bbb](https://github.com/informedica/GenPRES/commit/6ef45bbb9facc74599f1f47094150a0b13b541ab))
* *(ui)* Keep at most one nutrition section panel open ([a4cf3c8e](https://github.com/informedica/GenPRES/commit/a4cf3c8eca1d209810a84b2ecd6aa9cb24a12229))
* *(ui)* Show the remove button of a nutrition slot in its row ([366f566f](https://github.com/informedica/GenPRES/commit/366f566fe72b7d5c3c4bf4a527310486bd8bb027))
* *(ui)* Hide the total volume of a one-component order ([a75a35a3](https://github.com/informedica/GenPRES/commit/a75a35a39de5537955b402d57fcf98c9bedc7f2b))
* *(ui)* One prescribe for the completed nutrition orders ([da01037f](https://github.com/informedica/GenPRES/commit/da01037f1ce62ab6e554e7d825613237471a5e5d))
* *(ui)* Step the norm of a total while held down ([fee9c46d](https://github.com/informedica/GenPRES/commit/fee9c46d7a327a3349148409639c0f0c5be962c8))

### 🐞 Bug Fixes

* *(client)* Keep a part totals error until that part succeeds ([4e61a7be](https://github.com/informedica/GenPRES/commit/4e61a7be079cd1842349cf9c3595344e6d8e2917))
* *(client)* Remove a flush slot after its prescribe ([55fdf36f](https://github.com/informedica/GenPRES/commit/55fdf36f67bb7adf383f5c9ce6481dc5255fcfc8))
* *(genform)* Check reconstitution on the Formulary routes too ([d706b717](https://github.com/informedica/GenPRES/commit/d706b717ed1d8506c3190700566bc78ea49397d4))
* *(genform)* Count a substance limit only for a held substance ([333b33cd](https://github.com/informedica/GenPRES/commit/333b33cda1880bc0c41033a8b317c1c81e3c8308))
* *(genorder)* Snap a large step and floor it ([72342ea9](https://github.com/informedica/GenPRES/commit/72342ea9f18152a96b770b3aa824265d867233bf))
* *(ui)* Print the frequency and dose of a flush ([ea05dc14](https://github.com/informedica/GenPRES/commit/ea05dc1428d42af4a0ccb8ddffae28a58cebfa99))
* *(ui)* Keep a nutrition bar one line high on a phone ([d6f47a6a](https://github.com/informedica/GenPRES/commit/d6f47a6a7e284a47c2634c71200a531ed6582453))
* *(ui)* Give each nutrition order a reset of its own ([295deeb9](https://github.com/informedica/GenPRES/commit/295deeb914adbb86de5c66185e824f8ea460613f))
* *(ui)* Keep the dose type of a TPN or lipid slot ([b37c4dec](https://github.com/informedica/GenPRES/commit/b37c4dec93494966df0fdf49c0cd38b89dd75f41))
* *(ui)* Hold the completed orders prescribe while busy ([7218edc0](https://github.com/informedica/GenPRES/commit/7218edc0c3e0b17031d8a6e93230a256b9a1b99f))
* *(ui)* Count snapped large steps to the ceiling ([87399f16](https://github.com/informedica/GenPRES/commit/87399f16cf1fce0c91a337c919ef3fe201a9a591))
* *(ui)* Stop a held step button on a canceled touch ([211873c1](https://github.com/informedica/GenPRES/commit/211873c1c13a4959215b7440329f3397077b28c1))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/29001721f6da0518485ac7f3f87e3f4ec199384f..7abe6738056bade8d010a33fed913a5b257ab845)</small></strong>

## 0.1.2-alpha.67 - 2026-12-02

### 🚀 Features

* *(genorder)* Preset the median rate after a reset ([c89fa3b9](https://github.com/informedica/GenPRES/commit/c89fa3b98fc178949b8f0fb2630b6b6a6d212812))
* *(ui)* Show dose per time in nutrition summary ([c52e60f7](https://github.com/informedica/GenPRES/commit/c52e60f7ae8a1ffaa7164918fb32c7def4be22c0))
* *(ui)* Set TPN dose to 100% from the lock notice ([854efc41](https://github.com/informedica/GenPRES/commit/854efc41c8f69ec4d8ca84f368bbe8b73ffebc3a))

### 🐞 Bug Fixes

* *(genform)* Read UseGenName as a flag column ([e670aace](https://github.com/informedica/GenPRES/commit/e670aace201582bf88cd38158769a974d013817e))
* *(ui)* Keep the close button of a notice with an action ([6a4612d1](https://github.com/informedica/GenPRES/commit/6a4612d1ad2d062cccfcb5db93d96c52ab477d12))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/da8db652101beeecaefde6acf0175662d6d2604b..29001721f6da0518485ac7f3f87e3f4ec199384f)</small></strong>

## 0.1.2-alpha.66 - 2026-12-01

### 🚀 Features

* *(client)* Decide on the volume correction ([6b7fcf2d](https://github.com/informedica/GenPRES/commit/6b7fcf2db7bd88ab1fac041c360d6d42afd1ddec))
* *(genorder)* Show nutrition totals before orders ([efe93645](https://github.com/informedica/GenPRES/commit/efe936451341879ff1d79523bc5bf2e10b65f8b0))
* *(genorder)* Return the remaining volume with the totals ([07966061](https://github.com/informedica/GenPRES/commit/0796606138ae3eb481ca12507f183579a054ece5))
* *(genorder)* Set the dose to the volume norm ([45bdacf2](https://github.com/informedica/GenPRES/commit/45bdacf267139f4f31685bda6b3272b5e08d5206))
* *(server)* Set the dose of an order to the volume norm ([4f124871](https://github.com/informedica/GenPRES/commit/4f1248710596d5b68792415efb5c1689ec06c780))
* *(ui)* Show the volume norm notices with a button ([2403ee5c](https://github.com/informedica/GenPRES/commit/2403ee5cad4233d7b4d63186b891fffa9881c04c))

### 🐞 Bug Fixes

* *(api)* Keep clinical data out of the plan command log ([fcf15dc8](https://github.com/informedica/GenPRES/commit/fcf15dc8cbc01799cb7cb2448190d4dd9e479315))
* *(genorder)* Keep the dose floor after rounding ([4899ad87](https://github.com/informedica/GenPRES/commit/4899ad87834fb8255faba25ef079dde09c2e3b59))
* *(ui)* Disable the volume button while a request runs ([75c2d093](https://github.com/informedica/GenPRES/commit/75c2d093020685e223eadab2682f11a57de5ca18))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1c192babb53cff4be8b551ad193ac8676b710294..da8db652101beeecaefde6acf0175662d6d2604b)</small></strong>

## 0.1.2-alpha.65 - 2026-12-01

### 🚀 Features

* *(api)* Carry the norms of the totals ([a43b5527](https://github.com/informedica/GenPRES/commit/a43b552770550de54308ad9763b73c0865736be1))
* *(api)* Answer the totals query of an order context ([5bb064b3](https://github.com/informedica/GenPRES/commit/5bb064b38105de00132f23e92e44c069a79f7641))
* *(client)* Set and reset the norm of a total ([ebd18797](https://github.com/informedica/GenPRES/commit/ebd1879762513d6cfc6e42aa6874891a44b8c515))
* *(client)* Load the workbench totals query ([e805498d](https://github.com/informedica/GenPRES/commit/e805498de5cd8f3a64e751171ccea238dcc091ab))
* *(genform)* Add Id and RowNo to a dose rule row ([c749d100](https://github.com/informedica/GenPRES/commit/c749d1005ea21e76a76c303a58494ff1cae5b0fd))
* *(genform)* Add row ids to the DataId of a rule ([74a1c2e3](https://github.com/informedica/GenPRES/commit/74a1c2e359c14a0a26f204de221c7070afc351aa))
* *(genform)* Drop values a dose type does not use ([e79b96f3](https://github.com/informedica/GenPRES/commit/e79b96f337d5f0a4ab94b417b2aea353f0f5b4bf))
* *(genform)* Leave out a dose rule with a wrong value ([ad837fd9](https://github.com/informedica/GenPRES/commit/ad837fd9df501bba2e2f6a5d5cec9f9081a8d446))
* *(genform)* Check patient limits and max time ([3e269c19](https://github.com/informedica/GenPRES/commit/3e269c19bb0282bec39a506c54b61faea49d7c6c))
* *(genorder)* Check totals against plan norms ([3a5888b7](https://github.com/informedica/GenPRES/commit/3a5888b7394982f34c172419b1bfe25631b587ef))
* *(genorder)* Check totals against norms with source ([092e605c](https://github.com/informedica/GenPRES/commit/092e605cbe9c98623857f9985796e58394e93769))
* *(ui)* Edit the norm of a total in the totals bar ([dce4a4d8](https://github.com/informedica/GenPRES/commit/dce4a4d83d290703f77234d33a25b1152ce81906))
* *(ui)* Step buttons and linked bounds in the norm editor ([83271bf0](https://github.com/informedica/GenPRES/commit/83271bf0d7af3f131d7be9461a84d9bd0f1d9140))
* *(ui)* Show Prescribe totals with plan norms ([01d74717](https://github.com/informedica/GenPRES/commit/01d747177863d7181c6b7f1739f50ac5514bf3a1))
* *(ui)* Name custom norms in parenteral print ([6c615d4f](https://github.com/informedica/GenPRES/commit/6c615d4fa229536e8ccffaac91008dc21d972d92))

### 🐞 Bug Fixes

* *(genform)* List only used rows in the DataId ([cb0d468d](https://github.com/informedica/GenPRES/commit/cb0d468d5b9af999b66323af0e69b63482f817bd))
* *(genform)* Make the dose rule Id unique ([a130f525](https://github.com/informedica/GenPRES/commit/a130f5259c6d6fb2c8ccdc21f57f6dfb6badbea6))
* *(genform)* Write the location in the export ([e9347795](https://github.com/informedica/GenPRES/commit/e934779518a88a7d5d528f42d485cbf63dd03331))
* *(genunits)* Rename mIU to millionIU ([6c34e08e](https://github.com/informedica/GenPRES/commit/6c34e08e2ee02ac00e309abcef196b06cd0041c1))
* *(server)* Map the bounds of a norm back exactly ([d07b9da9](https://github.com/informedica/GenPRES/commit/d07b9da9fb7f43e278006b4b58296facdbc442fe))
* *(ui)* Keep a norm edit and show the notice only for plan totals ([c806283c](https://github.com/informedica/GenPRES/commit/c806283c22b570612f119915abdf23e9aa1daedb))
* *(ui)* Name the bound fields of the norm editor for a screen reader ([0ba2f8c3](https://github.com/informedica/GenPRES/commit/0ba2f8c3e2340f4b91bb8f0dcec093ed9839ee86))
* *(ui)* Keep each totals card at its own height ([6eb3a3b8](https://github.com/informedica/GenPRES/commit/6eb3a3b84d11792def80de043fb022f5fea1c4da))
* *(utils)* Write a console message under one lock ([9b692a73](https://github.com/informedica/GenPRES/commit/9b692a737ebeb97ce4e4a41ea1a4506646ce515d))
* *(zform)* Keep dose rule data in Dto round trip ([6fb89df8](https://github.com/informedica/GenPRES/commit/6fb89df872c50247f12a12ee65a056530d1e88f4))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/2ab462c3263309c2e4f42aefe909c0728696cc0d..1c192babb53cff4be8b551ad193ac8676b710294)</small></strong>

## 0.1.2-alpha.64 - 2026-11-29

### 🚀 Features

* *(ui)* Name the dose rule sources in the formulary heading ([87ab7463](https://github.com/informedica/GenPRES/commit/87ab746378a6d5e01558936871aa9995894c23be))

### 🐞 Bug Fixes

* *(genform)* Write the source name when a rule has no link ([2c5effed](https://github.com/informedica/GenPRES/commit/2c5effed81835e305e0a688a21faf3d9bfaac46f))
* *(genform)* Link an NKF name with an addition in parentheses ([4de2ba94](https://github.com/informedica/GenPRES/commit/4de2ba946b75d59c18653926020e5661441ccb33))
* *(utils)* Read a float as its exact decimal value ([6f2fbf25](https://github.com/informedica/GenPRES/commit/6f2fbf258de45c130a15e85fcc409a07c6c63d71))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/f611ae28e26443ef87bd118d71cdf2fd46963e83..2ab462c3263309c2e4f42aefe909c0728696cc0d)</small></strong>

## 0.1.2-alpha.63 - 2026-11-29

### 🚀 Features

* *(client)* Ask before Close session discards unsigned work ([e9c5e87f](https://github.com/informedica/GenPRES/commit/e9c5e87fef3e0eeece05ea965cacbca31087cd94))
* *(genform)* Warn for an ambiguous required link side ([4e5148f9](https://github.com/informedica/GenPRES/commit/4e5148f9f81ad7bfb86396913ffd847e0dfc4e08))
* *(ui)* Stack the summary bars of nutrition sections ([18c19e48](https://github.com/informedica/GenPRES/commit/18c19e484028de21eee619c5a9827228091d23b3))
* *(ui)* Give the enteral section a heading ([69b0c414](https://github.com/informedica/GenPRES/commit/69b0c414c3a97306464473ec679a95f58acd7b7d))
* *(ui)* Line up the nutrition summary chips ([e38de541](https://github.com/informedica/GenPRES/commit/e38de541acc7f703729f3c45ef6eaa8679ac6f89))
* *(ui)* Show the dose per kg in nutrition summaries ([b1d10cc4](https://github.com/informedica/GenPRES/commit/b1d10cc47fbf13ebd56414480a50219a43503371))
* *(ui)* Make the nutrition totals table compact ([571b3cc7](https://github.com/informedica/GenPRES/commit/571b3cc7bb94ec11d1f24c9265ae0926ca7617ac))
* *(ui)* Hide the table tools behind an arrow ([f3092075](https://github.com/informedica/GenPRES/commit/f30920757cf6fefd5a4d3650e9a5ca688925b028))
* *(ui)* Put the prescribe button in the filter row ([0b240dba](https://github.com/informedica/GenPRES/commit/0b240dbaad1e2b47b4a3071a29828b313be9cbaf))
* *(ui)* Show the route of each emergency list row ([d5e27413](https://github.com/informedica/GenPRES/commit/d5e274134866ff09c72fdfd31f1116a9c1d56c62))
* *(ui)* Tell apart emergency list rows of one name ([6850827d](https://github.com/informedica/GenPRES/commit/6850827d96426d221412d3269395e4b8c6877d0e))
* *(ui)* Show the state of each intake total with an icon ([0cd358e1](https://github.com/informedica/GenPRES/commit/0cd358e1dc59f07e456fbab5efee45fd75246193))
* *(ui)* Show the label of a totals icon in a tooltip ([45273d5c](https://github.com/informedica/GenPRES/commit/45273d5c84a1350d946715afbc05cdffbf81db93))
* *(ui)* Mark an order that carries an argumentation ([89ad0106](https://github.com/informedica/GenPRES/commit/89ad0106a5a1aec8a6ae1c1cb2e8ac180d98fd20))
* *(ui)* Switch parenteral columns on the panel width ([bf59ae47](https://github.com/informedica/GenPRES/commit/bf59ae478397ae0be7770ee131c0ba0ba5b653c9))

### 🐞 Bug Fixes

* *(client)* Let the TPN intake slider follow the dose ([808e4007](https://github.com/informedica/GenPRES/commit/808e4007287490dd7989e5b8f19c9daf0ec44c6a))
* *(genform)* Group a required link side as it is matched ([6fc4d94f](https://github.com/informedica/GenPRES/commit/6fc4d94fc7bddd7a821f7601f827ff0f6b31959f))
* *(genform)* Link FTK dose rules to the Farmacotherapeutisch Kompas ([acdd963f](https://github.com/informedica/GenPRES/commit/acdd963f05f454f4d11f2ffa00b84b2f7967d0b6))
* *(genform)* Apply the dose-check margin as a tolerance ([3c11307f](https://github.com/informedica/GenPRES/commit/3c11307f8d4e66f33134c81552de0a0d81b01957))
* *(genform)* Grade a dose below the norm minimum as under the norm ([1b0324fa](https://github.com/informedica/GenPRES/commit/1b0324fa53c0119b3ea5335d5a4d58ae4cac757d))
* *(genorder)* Write the norm of a total with a comma ([240ee802](https://github.com/informedica/GenPRES/commit/240ee802cddf0b6e24c6ac95afb9c49cf68caab0))
* *(ui)* Keep the focus on the table tools arrow ([149bdc45](https://github.com/informedica/GenPRES/commit/149bdc45e2aa9d41070e0507595bcfc47ea5a81c))
* *(ui)* Keep the line breaks of an argumentation tooltip ([65abf663](https://github.com/informedica/GenPRES/commit/65abf6638463f6f69fd1657e107eaba33b8498b0))
* *(ui)* Open the links of the Markdown views in a new tab ([e2f87d88](https://github.com/informedica/GenPRES/commit/e2f87d88d325e0f1d03bc79e73e6ae2332ea37ce))
* *(ui)* Fit the quantity fields in the parenteral columns ([e421cbf6](https://github.com/informedica/GenPRES/commit/e421cbf6dd9551ee036ac0300a706f5aa4f8cc1f))
* *(utils)* Keep a Dutch number on one line ([617990f2](https://github.com/informedica/GenPRES/commit/617990f2785349eb4b65b4b55ba6a554bcd5eb0b))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/de9b912262b8b3b3b44bd00e6b8455b6f4576de8..f611ae28e26443ef87bd118d71cdf2fd46963e83)</small></strong>

## 0.1.2-alpha.62 - 2026-11-27

### 🚀 Features

* *(genorder)* Flag totals outside target range ([80ecc21e](https://github.com/informedica/GenPRES/commit/80ecc21ec88f6b0e4f0b86fe1faf2aaf77f2005e))
* *(ui)* Color a total outside its target range ([2bfe8fac](https://github.com/informedica/GenPRES/commit/2bfe8fac1a851aee8dac456b9488e52711daeed3))

### 🐞 Bug Fixes

* *(genform)* Match solution rule GPKs to dose rule ([180a7684](https://github.com/informedica/GenPRES/commit/180a76844678b14d9698378be3a7c6832509847e))
* *(genorder)* Match a reconstituted order to its FormRoute row ([31d8082e](https://github.com/informedica/GenPRES/commit/31d8082e356d607c6c0e829ef013fd79f5c5be92))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/17fb10a481758cb0e3346ccf101e5e71ee622b20..de9b912262b8b3b3b44bd00e6b8455b6f4576de8)</small></strong>

## 0.1.2-alpha.61 - 2026-11-26

### 🚀 Features

* *(genform)* Read the solution rule value columns ([ea09788b](https://github.com/informedica/GenPRES/commit/ea09788b0d4b29df7de974e1c8d67c11ed478f55))
* *(genform)* Give a solution rule its ids ([3bfd6aeb](https://github.com/informedica/GenPRES/commit/3bfd6aeb618822e8120c6fed1ff15a2865a8832e))
* *(genform)* Narrow solution rule products by GPKs and HPKs ([e76bd473](https://github.com/informedica/GenPRES/commit/e76bd47380c7a8256885ea4c55b492c88749063e))
* *(genform)* Export the solution rules as TSV ([6fe82e5c](https://github.com/informedica/GenPRES/commit/6fe82e5cc9a7208923813e1018b0cf4231b91250))
* *(genform)* Lay out solution rules as preparation steps ([d9cee130](https://github.com/informedica/GenPRES/commit/d9cee130c4a62b1554b1150a93af2c541d622743))
* *(genform)* Show shelf life, pH and line notes ([b9093cb6](https://github.com/informedica/GenPRES/commit/b9093cb6322f66a70c77d16a5a6d34606455df95))
* *(genform)* Read the reconstitution shelf life ([b8d379e6](https://github.com/informedica/GenPRES/commit/b8d379e6f1797df40575a908cc1c3bcbc50a70cc))
* *(genform)* Show the predilution rules in the parenteralia ([8894226f](https://github.com/informedica/GenPRES/commit/8894226f850fc3f4b0c303b7a152c59674879bb0))
* *(ui)* Style the parenteralia headings and lists ([6daf7298](https://github.com/informedica/GenPRES/commit/6daf7298ec3b67caeb9af78682381bb7712dc697))
* *(ui)* Filter the parenteralia by the patient ([c5a72564](https://github.com/informedica/GenPRES/commit/c5a725646f7d02b402361359c4f5fad08f904119))
* *(ui)* Open every table in the default density ([4c929abb](https://github.com/informedica/GenPRES/commit/4c929abbaa6aefbe68a7ccd4472c1265f6cb6932))

### 🐞 Bug Fixes

* *(client)* Ignore a page reply for another patient ([fa5e1b63](https://github.com/informedica/GenPRES/commit/fa5e1b6323a9ad23e29be5f3a4b3e70c8da7b67d))
* *(genform)* Ignore the source text in the row checks ([1b55ff1c](https://github.com/informedica/GenPRES/commit/1b55ff1c616354976d9a197907f4dcd4fc1778ec))
* *(genform)* Keep the first source text of a solution rule ([ca2f6a85](https://github.com/informedica/GenPRES/commit/ca2f6a851cf2c6cc2a9c69b037b02348c1f40050))
* *(genform)* Check solution rule HPKs on the G-Standaard ([8d133688](https://github.com/informedica/GenPRES/commit/8d13368890460a077d7496358a571db513b28e37))
* *(genform)* Name the dilution target of a combination ([eb156923](https://github.com/informedica/GenPRES/commit/eb1569235a3a41cdd61d5064a1f16cac7472bf3e))
* *(genform)* Give line advice per preparation ([6ed66628](https://github.com/informedica/GenPRES/commit/6ed66628d71ebd1d1d2dbcafa4502a282d88ff82))
* *(genform)* Keep the age of a dose rule for adults ([adb90679](https://github.com/informedica/GenPRES/commit/adb90679ce2acc983234452e391706ac52999930))
* *(genform)* Warn once per adult dose rule with an age ([b2e52213](https://github.com/informedica/GenPRES/commit/b2e5221353309a060da9088a4e1109e0b7520e3b))
* *(genform)* Select predilution rules by department ([350deab8](https://github.com/informedica/GenPRES/commit/350deab8c5881eee77b7ad199f191071996a9665))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/a3b03aea9bdc702d25c15a9c8f77147d96f4c842..17fb10a481758cb0e3346ccf101e5e71ee622b20)</small></strong>

## 0.1.2-alpha.60 - 2026-11-24

### 🚀 Features

* *(api)* Add the plan command that adds order contexts ([a219ccb6](https://github.com/informedica/GenPRES/commit/a219ccb6d0d23d448daa1919388a7ce696c10735))
* *(client)* Take the hospital from the server ([ab897569](https://github.com/informedica/GenPRES/commit/ab8975691a38875ec7ba57dd88e59c2fdfe6e1b0))
* *(client)* Show the emergency list from the server ([79b29953](https://github.com/informedica/GenPRES/commit/79b29953c732c073df9f2823da8fe2a84fd73547))
* *(client)* Open a chosen emergency list row to prescribe ([9c72c18d](https://github.com/informedica/GenPRES/commit/9c72c18d3ea4c12bf5280c1a46704d185674e214))
* *(client)* Prescribe checked emergency list rows ([46b2959d](https://github.com/informedica/GenPRES/commit/46b2959d2832bdd985e4b1891e41e482dbf570a8))
* *(client)* Show the continuous list from the server ([c8665ea5](https://github.com/informedica/GenPRES/commit/c8665ea5e298aa582e4a6eb027cd5b0e9d564ab9))
* *(client)* Prescribe from the continuous list ([24ce9e29](https://github.com/informedica/GenPRES/commit/24ce9e29a9d990d6f7443497b92358e15fee9f0c))
* *(gencore)* Add the edit that sets the patient location ([9e8ff268](https://github.com/informedica/GenPRES/commit/9e8ff268e2017b2c768275e59094458059699b21))
* *(gencore)* Calculate the emergency interventions ([df2af8d8](https://github.com/informedica/GenPRES/commit/df2af8d854499fe3fe45fecd7748f2ffee254808))
* *(genform)* Read the adjust unit of a solution rule ([82f42507](https://github.com/informedica/GenPRES/commit/82f42507bfc0ae1125cf784686b275cbcfd50ae5))
* *(genform)* Read solution limits in their adjust unit ([12b44b09](https://github.com/informedica/GenPRES/commit/12b44b0993ed396b1b2c4247eb9672d2f6a626eb))
* *(genform)* Check the adjust units of solution rules ([78027420](https://github.com/informedica/GenPRES/commit/78027420791df31a9abe3722e9c63a42a7b7c6b7))
* *(genform)* Pass the solution limits per adjust on ([bf0beaa8](https://github.com/informedica/GenPRES/commit/bf0beaa841e7d72fa0e37b2ed1ec149c06d58fed))
* *(genform)* Read the new reconstitution columns ([39b54702](https://github.com/informedica/GenPRES/commit/39b5470298193e0130170c14961674cf6a591292))
* *(genform)* Match a reconstitution to the patient ([0c12dc51](https://github.com/informedica/GenPRES/commit/0c12dc5151ed2e50e97502fd90d54d6a5d917f94))
* *(genform)* Add the solvent substances on reconstitution ([0b9720a3](https://github.com/informedica/GenPRES/commit/0b9720a3aa40c81d9b9536c73b1aff55e7717e57))
* *(genform)* Carry the reconstitution on the product ([980d6ca7](https://github.com/informedica/GenPRES/commit/980d6ca7e984066e246f4312f2d9ba3e66f40ec6))
* *(genform)* Add predilution rules for a liquid ([8b406997](https://github.com/informedica/GenPRES/commit/8b406997b930f15056f97e2722869034d925fc41))
* *(genform)* A pre-diluted product carries its predilution ([f1cf1d14](https://github.com/informedica/GenPRES/commit/f1cf1d14fb9920c6be3b44ea56e4e8c78bb97957))
* *(genform)* Read the product volume of a predilution ([c4d7d908](https://github.com/informedica/GenPRES/commit/c4d7d908de07a8f661f20363bd4fb0de517a9fa4))
* *(genform)* Pre-dilute the products of the prescription rules ([a278adb8](https://github.com/informedica/GenPRES/commit/a278adb84c5c4c7e0b6f9f671f5529b6cf75df90))
* *(genform)* Rule sets for every category ([0e1780b8](https://github.com/informedica/GenPRES/commit/0e1780b874b196688b5f8760df004b21116d0587))
* *(genform)* Match a solution rule location ([9abf377b](https://github.com/informedica/GenPRES/commit/9abf377b4e691f89cfd8407e4314178db750fe67))
* *(genform)* Remove the default department ([0d055b1e](https://github.com/informedica/GenPRES/commit/0d055b1ea691850b26540428bec4b1429da13d2f))
* *(genform)* Print the patient text in the formulary ([b5cb894c](https://github.com/informedica/GenPRES/commit/b5cb894c5f94eb7509fcfeb486f5a64180ee2669))
* *(genorder)* Take the order adjust unit from the rules ([3bfe8cc6](https://github.com/informedica/GenPRES/commit/3bfe8cc6dda8e82415ed0f1c1521e5e45c16fb4b))
* *(genorder)* Add the component quantity per adjust ([78ea3a59](https://github.com/informedica/GenPRES/commit/78ea3a59e825262e85494313e3e78e5a07329e31))
* *(genorder)* Set the component limit per adjust ([ccaa292c](https://github.com/informedica/GenPRES/commit/ccaa292c2af95d93d39c8d520b48e2498777242c))
* *(genorder)* Add the item quantity per adjust ([1580315f](https://github.com/informedica/GenPRES/commit/1580315fe0a3de1c174a6f89742aef987fb56791))
* *(genorder)* Set the item limit per adjust unit ([efdfa503](https://github.com/informedica/GenPRES/commit/efdfa50396b0e8745314178cf1bbfc7b275d4ff6))
* *(genorder)* Add the orderable quantity per adjust ([e0407768](https://github.com/informedica/GenPRES/commit/e0407768b9e65f4a519dee1d658884df1f84fc08))
* *(genorder)* Set the orderable limit per adjust unit ([18e15efd](https://github.com/informedica/GenPRES/commit/18e15efd844651cf9ea18cd5f658d61fe588e655))
* *(genorder)* Split a rule per reconstitution solvent ([d9005cd6](https://github.com/informedica/GenPRES/commit/d9005cd6ed985015c1079560647212f8825d58f2))
* *(genorder)* Carry the reconstitution in the order ([c7e8b50a](https://github.com/informedica/GenPRES/commit/c7e8b50a3764aaa5d436b2d863d4bcc955a53e99))
* *(genorder)* Show the reconstitution solvent in the scenario ([c31a6bf7](https://github.com/informedica/GenPRES/commit/c31a6bf78a3a00602654eb953869afc7ca1c312d))
* *(genorder)* Carry the predilution in the order product ([eb214cf1](https://github.com/informedica/GenPRES/commit/eb214cf1f33a6ac8e09b3af992fc6f2d162f9f47))
* *(genorder)* Calculate the standard orders ([f4935448](https://github.com/informedica/GenPRES/commit/f493544832c06c0decb39e0657e7f3bee2415443))
* *(genorder)* Preset a timed order to its medians ([ca70958a](https://github.com/informedica/GenPRES/commit/ca70958a504ed04d47daa609e3713e6bd357a5a0))
* *(genorder)* Add the advice of a standard order ([a92869ab](https://github.com/informedica/GenPRES/commit/a92869abc5986635c311cb1541538ad1c2075297))
* *(genorder)* Calculate the standard infusions ([37a4eadc](https://github.com/informedica/GenPRES/commit/37a4eadc76f5b6461c6e0fab9336955d64390b4f))
* *(server)* Skip unknown RuleSets categories ([efc63bfe](https://github.com/informedica/GenPRES/commit/efc63bfe6c08a58030e8d1a1386c1b1fea2ef615))
* *(server)* Add the locations and a default location ([5b2c2ba0](https://github.com/informedica/GenPRES/commit/5b2c2ba04ce11d1d6fde69af5e626eb0c1c333fe))
* *(server)* Calculate the emergency list rows ([22e78e74](https://github.com/informedica/GenPRES/commit/22e78e74a1802437cba77711b2dde23d5171317c))
* *(server)* Send the calculated emergency interventions ([e7726475](https://github.com/informedica/GenPRES/commit/e7726475c909f0b63cc21ec8e66dda370d1e0a10))
* *(server)* Answer the continuous medication list ([7f67b3a8](https://github.com/informedica/GenPRES/commit/7f67b3a8ed97fbc48cf6a708124b7eb97c701ba1))
* *(utils)* Read the sheets of an xlsx workbook ([61d789e6](https://github.com/informedica/GenPRES/commit/61d789e6a1d5262bb53dee138593365f747deb32))
* *(utils)* Warn when a sheet has hidden rows ([dbcb135b](https://github.com/informedica/GenPRES/commit/dbcb135b6fa95fef08bf656b31c2017fc2b75b37))

### 🐞 Bug Fixes

* *(client)* Send the chosen hospital with every patient call ([1c248fef](https://github.com/informedica/GenPRES/commit/1c248fef0a8a1c6d50dbe6a81632570bdb4fb53d))
* *(client)* Take the hospital from the patient answer ([10eba072](https://github.com/informedica/GenPRES/commit/10eba072265c573bcc500dc62ba8c71f3268bd40))
* *(genform)* Tell diluents apart in adjust unit checks ([b30bbdc5](https://github.com/informedica/GenPRES/commit/b30bbdc5eeb577a40a6d35182d28d1ddd30db4af))
* *(genform)* Compare products and pair shared rules ([160703a8](https://github.com/informedica/GenPRES/commit/160703a8bfecb9c79a95be1a251632d49c75142e))
* *(genform)* Reject volumes of 0 mL or less ([3f06cbc8](https://github.com/informedica/GenPRES/commit/3f06cbc88da34d7501e51e0b4b929ed7816829bc))
* *(genform)* Give a failed load empty predilutions ([4179f4b1](https://github.com/informedica/GenPRES/commit/4179f4b10d5a9aa17451d9514af2f7307c6ad86c))
* *(genform)* Match a rule location only at that location ([33298a7a](https://github.com/informedica/GenPRES/commit/33298a7adb59d83e1e0dec1cff13588191b54422))
* *(genorder)* Readjust the component quantity per adjust ([3ea39ac3](https://github.com/informedica/GenPRES/commit/3ea39ac36b853cb29e053ef079b0c95bd13690d1))
* *(genorder)* Keep the item concentration format without markup ([b0c4993a](https://github.com/informedica/GenPRES/commit/b0c4993aa45724873398b0e56d9db244311630fb))
* *(genorder)* Refuse a nutrition slot without rule set rows ([5a46573c](https://github.com/informedica/GenPRES/commit/5a46573cbe936d58ccfdd4a778eb92281b40e509))
* *(genorder)* Take the advice from the order limits ([f8d4d5a4](https://github.com/informedica/GenPRES/commit/f8d4d5a42076441b88fc6b9747d4fe160d2107e4))
* *(server)* Offer no department as a department choice ([ef59c615](https://github.com/informedica/GenPRES/commit/ef59c61541d89a7000fccb9af0c8de9e6868af8f))
* *(server)* Keep the space between a value and its unit in a text ([312f2290](https://github.com/informedica/GenPRES/commit/312f2290c5ed1eccb03e83c4b8060664c23c2fc6))
* *(ui)* Leave the department empty with one ward ([193fbcc9](https://github.com/informedica/GenPRES/commit/193fbcc963ee4ad751717365411a131d08ef8412))
* *(ui)* Check rows in the card view on small screens ([950b01b9](https://github.com/informedica/GenPRES/commit/950b01b976f4d9259ec9bbaae2450a278ba3f492))
* *(ui)* Name the card checkboxes for screen readers ([70f1f1c2](https://github.com/informedica/GenPRES/commit/70f1f1c26d20073a250a3f98e31c63fd868e4ed8))
* *(ui)* Show a bold number without spaces around it ([caaf3e42](https://github.com/informedica/GenPRES/commit/caaf3e42be3432600ce4188728f6ae80b474a49b))
* *(utils)* Keep small numbers and narrow rows in xlsx ([1b79a8d2](https://github.com/informedica/GenPRES/commit/1b79a8d2ad3c3cebaff6cd6c609d3551f60be10a))
* *(utils)* Read the sheets from one workbook download ([873b0bb2](https://github.com/informedica/GenPRES/commit/873b0bb2d608fca85847254f15bd065c12c73e89))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/44f041c208f5c9fa24de4d0f1d7c4bb05f59e074..a3b03aea9bdc702d25c15a9c8f77147d96f4c842)</small></strong>

## 0.1.2-alpha.59 - 2026-11-20

### 🚀 Features

* *(ui)* Show cut-off select text in a tooltip ([c103063d](https://github.com/informedica/GenPRES/commit/c103063d2b567ec135c5445a8e560c357dc930f5))
* *(ui)* Open the weight and height lists at the estimate ([38256e99](https://github.com/informedica/GenPRES/commit/38256e99aba828613e057bd2cf4d4ea416e032c6))
* *(ui)* Open the patient panel closed for complete data ([93a13546](https://github.com/informedica/GenPRES/commit/93a13546e339e7a280835a67b168189d7207e01b))

### 🐞 Bug Fixes

* *(ui)* Check the tooltip again when the select label changes ([bc408c84](https://github.com/informedica/GenPRES/commit/bc408c842523c744703a2aa3652efb67ddcabf44))
* *(utils)* Keep running builds when the bounded memo is full ([4ad1d277](https://github.com/informedica/GenPRES/commit/4ad1d27786ee4de4faf4ade998641f05d30fd888))

### ⚡ Performance Improvements

* *(genform)* Narrow the solution and renal rules per generic ([dedd35ad](https://github.com/informedica/GenPRES/commit/dedd35ad0c1c9b17de55f8071660ffeac031a7bc))
* *(genform)* Cache the prescription rules of a patient ([299175ad](https://github.com/informedica/GenPRES/commit/299175ad462e0abd8526ed5ffe740f06df4cc6d2))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/65c6514502660976a5218fa940e7eea8e6034e84..44f041c208f5c9fa24de4d0f1d7c4bb05f59e074)</small></strong>

## 0.1.2-alpha.58 - 2026-11-19

### 🚀 Features

* *(api)* Send the patient data options to the client ([b0c7db5e](https://github.com/informedica/GenPRES/commit/b0c7db5eccaab2c4992ab008ba328b0c81c28064))
* *(client)* Send each patient panel edit to the server ([319b6b90](https://github.com/informedica/GenPRES/commit/319b6b90ae667e17bd74b5c3816625c73d718da1))
* *(client)* Take the patient panel lists from the options ([e6d43b42](https://github.com/informedica/GenPRES/commit/e6d43b421bbb8a6601281dfd3cd74dd350c6dfa0))
* *(gencore)* Make the measurement date optional ([f6c4481b](https://github.com/informedica/GenPRES/commit/f6c4481b3206ef0b7102b11a95c2baf45b0ce24f))
* *(gencore)* Take the department as a Dto per kind ([bb2f693a](https://github.com/informedica/GenPRES/commit/bb2f693aa47932732e59576fcc56b94782f277c9))
* *(gencore)* Set the adult mark and gestational age need ([67d031b4](https://github.com/informedica/GenPRES/commit/67d031b49667e990570f0f55fe1efd3fd1fdb984))
* *(gencore)* Read calculation weights and heights ([6db20965](https://github.com/informedica/GenPRES/commit/6db209657cff929156f0eb92c3c429dd0ce86e93))
* *(gencore)* Read the eGFR band options ([e7770d2f](https://github.com/informedica/GenPRES/commit/e7770d2f9a89492de94e2a5a873467ad7d744699))
* *(gencore)* Estimate and offer options in patient data ([14abeb6c](https://github.com/informedica/GenPRES/commit/14abeb6c5f9d4c45355a42dd6fb027d7741d1289))
* *(gencore)* Round a measured weight and height ([53fd23e4](https://github.com/informedica/GenPRES/commit/53fd23e4949f9295a5db613d64bd66a7def882a5))
* *(gencore)* Apply a patient data edit to the Dto ([66c4d258](https://github.com/informedica/GenPRES/commit/66c4d2587beabb10abf5e1d3979c03c696d080aa))
* *(mcp)* Take the age parts and pass the resources ([ff5fcec1](https://github.com/informedica/GenPRES/commit/ff5fcec19d32b904dac2fa13c1429c6447635203))
* *(server)* Complete the patient data through GenCORE ([344b7e6e](https://github.com/informedica/GenPRES/commit/344b7e6e85e78d889381d7b5ba1b6ad5ea0d05b8))
* *(server)* Estimate a signed version again when aged ([4ad25181](https://github.com/informedica/GenPRES/commit/4ad251815a40266688f0f77f26ffa8c6afdbfad3))

### 🐞 Bug Fixes

* *(api)* Compare patient data without the options ([f47dcf8a](https://github.com/informedica/GenPRES/commit/f47dcf8a0abf56a8f48c31a582df4306e909e803))
* *(client)* Leave the options out of the plan-behind check ([7ebf8eb4](https://github.com/informedica/GenPRES/commit/7ebf8eb413a22cd4c608740ab77acac3012dd0bf))
* *(client)* Treat empty patient data with options as blank ([cb70e480](https://github.com/informedica/GenPRES/commit/cb70e4807c6edec63ac07830cd453418a68e05e3))
* *(gencore)* Trim department names in the Dto ([b6870cc9](https://github.com/informedica/GenPRES/commit/b6870cc9a54b7a19f115af494b64f3ae4afb3e84))
* *(gencore)* Refuse calculation values that round to 0 ([1967703e](https://github.com/informedica/GenPRES/commit/1967703e63ea793dc74053f440a48a778baead64))
* *(gencore)* Compare a measurement by date and value ([8a3be6e3](https://github.com/informedica/GenPRES/commit/8a3be6e3b20e29ef582cdff5c85f8c9483a37de8))
* *(gencore)* Refuse an unknown renal edit, reset the department ([78d1669f](https://github.com/informedica/GenPRES/commit/78d1669f9937c67fcf34db6cbd9521d4a7fb3971))
* *(genform)* Compare departments in rule overlap checks alike ([511b1e2c](https://github.com/informedica/GenPRES/commit/511b1e2c2a1928c15c9ebf460b33a72bfa33b3ea))
* *(genorder)* Limit a timed dose to its interval ([95fad8a8](https://github.com/informedica/GenPRES/commit/95fad8a874d3de0660ac1c3f8d0a35aace82ca06))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/719d8833e62f8c96678df9397d124b63792da4e0..65c6514502660976a5218fa940e7eea8e6034e84)</small></strong>

## 0.1.2-alpha.57 - 2026-11-18

### 🐞 Bug Fixes

* *(api)* Calculate the float precision ([f8c39e7c](https://github.com/informedica/GenPRES/commit/f8c39e7c698356e29fd6730a0687d6fbb8a76665))
* *(api)* Correct the precision at a power of ten ([9a406d8a](https://github.com/informedica/GenPRES/commit/9a406d8a940bedfa63996657297d3e841acd8a23))
* *(gencore)* Give an infinite eGFR no band ([f7f0c9b7](https://github.com/informedica/GenPRES/commit/f7f0c9b75a70ecda9fcc696f6cf874873da681c8))
* *(gencore)* Refuse a birth date in the future ([7271b95e](https://github.com/informedica/GenPRES/commit/7271b95e6b5b1d689c1106034d81e79c6ecfadfc))
* *(genorder)* Step up from the increment ([49dc9287](https://github.com/informedica/GenPRES/commit/49dc9287c923e116a1fe04265e464df34fe33a6b))
* *(genorder)* Return the norm dose itself ([d93d94df](https://github.com/informedica/GenPRES/commit/d93d94df177250c8d5abd5e96df3450e71ce8f6d))
* *(genorder)* Print a norm or range beyond a decimal ([14909087](https://github.com/informedica/GenPRES/commit/14909087a9c7cea3e8980252aa28a1d3c3d7faa8))
* *(genunits)* Print a value beyond a decimal ([6925ef51](https://github.com/informedica/GenPRES/commit/6925ef51beb7a257662fc52feb359dadf722a62a))
* *(server)* Return the patient error of a formulary request ([6fe46aa0](https://github.com/informedica/GenPRES/commit/6fe46aa061bdc03a53be6d2e793ed57c03a764b8))
* *(server)* Sign a plan on the date of its challenge ([0fb13eb9](https://github.com/informedica/GenPRES/commit/0fb13eb905234a0320f055d3e0fc4b78900a8603))
* *(server)* Give GENPRES_DEBUG the default 0 ([9b654d8e](https://github.com/informedica/GenPRES/commit/9b654d8ef86173be821d7175ddd9d1225ab04d50))
* *(utils)* Keep digits in Dutch number format ([4868e1e3](https://github.com/informedica/GenPRES/commit/4868e1e35dad73a8de944ffff93bb95d8bcd2a54))
* *(utils)* Print large numbers and full decimals ([a41c8b4e](https://github.com/informedica/GenPRES/commit/a41c8b4e7363000e03d657dfaf6f408c53497894))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/ad762bbfa3ec1069c2d876523d6d934ad543c18c..719d8833e62f8c96678df9397d124b63792da4e0)</small></strong>

## 0.1.2-alpha.56 - 2026-11-13

### 🐞 Bug Fixes

* *(genform)* Reword the undiluted concentration warning ([eb650c9d](https://github.com/informedica/GenPRES/commit/eb650c9dc4ed1cf27709d4ac1f5616086222c0f3))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/bde1e4efda533532e16390789f08b0bd117cf1e3..ad762bbfa3ec1069c2d876523d6d934ad543c18c)</small></strong>

## 0.1.2-alpha.55 - 2026-11-12

### 🐞 Bug Fixes

* *(genform)* Restore the solution rule name ([13b38436](https://github.com/informedica/GenPRES/commit/13b384369f736cea3db1da4e004461be76ff2516))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/5a22b6f38e31846bda068ab6764373ab9526a145..bde1e4efda533532e16390789f08b0bd117cf1e3)</small></strong>

## 0.1.2-alpha.54 - 2026-11-12

### 🚀 Features

* *(client)* Translate the alert and server error texts ([d3cb19a6](https://github.com/informedica/GenPRES/commit/d3cb19a6780809f2dd5a0c65e55878208bf2248d))
* *(client)* Translate the patient text and renal options ([477e5402](https://github.com/informedica/GenPRES/commit/477e5402bdff609000720618b185a0bfe5548156))
* *(client)* Translate the order and nutrition labels ([d4405290](https://github.com/informedica/GenPRES/commit/d4405290a5799e82fe2c4757ac350ddedbcd6bd2))
* *(client)* Translate the shell and settings texts ([df0fd899](https://github.com/informedica/GenPRES/commit/df0fd8997132318925af0373e29626731519ba69))
* *(genorder)* Apply component concentration limit ([dc01773e](https://github.com/informedica/GenPRES/commit/dc01773edef85c55d501d7dcdd80207443bd653a))
* *(ui)* Show the TPN composition lock as a notice ([ef0a43a0](https://github.com/informedica/GenPRES/commit/ef0a43a0c2bd00fa0721eb6d1f5dce30b859acac))

### 🐞 Bug Fixes

* *(client)* Make every term fallback English ([34e0081c](https://github.com/informedica/GenPRES/commit/34e0081cd246fb46b57f48161361bc5303438802))
* *(client)* Switch the last four fallbacks to English ([c8ce4fa3](https://github.com/informedica/GenPRES/commit/c8ce4fa3d1a9a6729dfcd36d251e8714f6804bfe))
* *(client)* Unwrap the age words of the patient text ([e2cae8ca](https://github.com/informedica/GenPRES/commit/e2cae8caea03c1c665e570db09e39640d89787b9))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/f1de12cbe91280be20d6385d5b473f88af35a1a4..5a22b6f38e31846bda068ab6764373ab9526a145)</small></strong>

## 0.1.2-alpha.53 - 2026-11-11

### 🚀 Features

* *(client)* Show the weight and height in use ([597a5670](https://github.com/informedica/GenPRES/commit/597a5670bd5b28c90da8a7bbaac53de48cd42173))
* *(genform)* Keep only dilution rules that limit a component ([6888c364](https://github.com/informedica/GenPRES/commit/6888c3640078622fd25529f2ed424a28abbc6112))
* *(genform)* Load dose rules whose dilution rule limits them ([b3595910](https://github.com/informedica/GenPRES/commit/b3595910dc4f3c4ba4e04d4aa6ec7e998c6c9f29))
* *(genform)* Warn for dose and dilution ranges no order meets ([f00d9fc8](https://github.com/informedica/GenPRES/commit/f00d9fc88ddd2b05a85866be84a7053bad97b551))
* *(genform)* Warn about repeated dilution limit targets ([94005dff](https://github.com/informedica/GenPRES/commit/94005dff9ee1a3b014bfedfd3105bce86e30ce44))
* *(genorder)* Limit Totals rows by gestational age ([16c8b48f](https://github.com/informedica/GenPRES/commit/16c8b48ff5eb685ffcf734765c08e2f957b6f46e))
* *(ui)* Line up supplement fields with the feeding fields ([fea8e897](https://github.com/informedica/GenPRES/commit/fea8e8971b621b33116aa10282fbc7bca4fe45ca))
* *(ui)* Add supplements from a menu ([6956cb1d](https://github.com/informedica/GenPRES/commit/6956cb1d65e33ba8cccce2c7b1d84cfe31bb47b8))
* *(ui)* Put the scenario card actions on the action bar ([ff018208](https://github.com/informedica/GenPRES/commit/ff0182084bce70eb7a50338300ec27e6dd6f3f6f))

### 🐞 Bug Fixes

* *(genform)* Check the first dilution limit of a component ([65dcb354](https://github.com/informedica/GenPRES/commit/65dcb3549a93d39a7aa2b7f9d2140da0eb98bfc0))
* *(genform)* Keep dose rules without limits in the export ([a14c935b](https://github.com/informedica/GenPRES/commit/a14c935b3b36473baaca5563d0107a454fb49a1b))
* *(genorder)* Read back a medication with a placeholder product ([be208c37](https://github.com/informedica/GenPRES/commit/be208c371f2a979df93385e6640d2f76f38c1fd2))
* *(genorder)* Read a null value array without throwing ([cfacac21](https://github.com/informedica/GenPRES/commit/cfacac219fadda3ac8e5f8a172a42559995b6248))
* *(genorder)* Give the right refusal for dose rules without limits ([383eb961](https://github.com/informedica/GenPRES/commit/383eb961919341d95c8a211240d47c6b66956d53))
* *(genorder)* Check reconstituted products in the refusal ([12c9eb95](https://github.com/informedica/GenPRES/commit/12c9eb95ed2748af8e1732939caa07490577df95))
* *(ui)* Give feeding and supplement rows the same column widths ([c302c41d](https://github.com/informedica/GenPRES/commit/c302c41db1c1150b8db9f98d96bd584bf9bad728))
* *(ui)* Make the bin work from the keyboard ([e8ca7352](https://github.com/informedica/GenPRES/commit/e8ca73520ea3a9c1439be23f8dbf3bee18fb82b8))
* *(ui)* Keep the dose in place under a notice ([4f6639b0](https://github.com/informedica/GenPRES/commit/4f6639b042f1dd9f72ea41a092bb3f4423758676))
* *(ui)* Pad shorter order text lines to all columns ([725ed635](https://github.com/informedica/GenPRES/commit/725ed63511b0407f91999914f5101c66ec3a8df8))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/34354d025708bd01f2f8438a1259da754e98da04..f1de12cbe91280be20d6385d5b473f88af35a1a4)</small></strong>

## 0.1.2-alpha.52 - 2026-11-11

### 🚀 Features

* *(client)* Switch additives and choose the diluent ([1dc10826](https://github.com/informedica/GenPRES/commit/1dc10826cbc2c2a497d3f6962dc5ed911760a6db))
* *(genform)* Add the diluent of a dilution rule ([068fdc60](https://github.com/informedica/GenPRES/commit/068fdc609670f3ad3baef50207dc39fd710dd424))
* *(genorder)* Switch only additives on and off ([20cb6cfa](https://github.com/informedica/GenPRES/commit/20cb6cfad5e35bec4ea0325fb594030b578d124c))
* *(genorder)* Let a prescriber select no additive ([bed2ee56](https://github.com/informedica/GenPRES/commit/bed2ee569518d95a5ba84815ed03549c834d8646))
* *(genorder)* Keep component quantities on a toggle ([8901077a](https://github.com/informedica/GenPRES/commit/8901077a5451cada9cdfeea66618bc1abd811046))
* *(genorder)* Keep the dose rule components on the filter ([a5a51ab1](https://github.com/informedica/GenPRES/commit/a5a51ab13debad0af35912dade6ad5fd71e96c0e))

### 🐞 Bug Fixes

* *(client)* Wait for counted clicks before a composition pick ([d3d3256d](https://github.com/informedica/GenPRES/commit/d3d3256d5bbbbe5233515cab5b910946ddda774e))
* *(genform)* Refuse a diluent clash whatever diluent is chosen ([983b6291](https://github.com/informedica/GenPRES/commit/983b6291c0c6212daf19c293e5765a2bccbe597c))
* *(genorder)* Restore quantities on the server route ([0c2386fd](https://github.com/informedica/GenPRES/commit/0c2386fd9c302d46ee6500ba147e784e1163119f))
* *(genorder)* Drop component options of another rule ([307b3abb](https://github.com/informedica/GenPRES/commit/307b3abb4a11de74e2cc1776c4e95b7f17445d46))
* *(genorder)* Reset components on any changed seed pick ([a7bcf400](https://github.com/informedica/GenPRES/commit/a7bcf400ee897f7f237ad4412d7fa6985f5c00c7))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/badc37a36fcd9e9a2fffb056ca1bfb9b3811b05a..34354d025708bd01f2f8438a1259da754e98da04)</small></strong>

## 0.1.2-alpha.51 - 2026-11-10

### 🚀 Features

* *(genform)* Read the new Formulary columns ([00dfdd4c](https://github.com/informedica/GenPRES/commit/00dfdd4c65be7cf685f70623374a2f57804ab77e))
* *(genform)* Read virtual product form and routes ([6db492a3](https://github.com/informedica/GenPRES/commit/6db492a395a2c9d4bb73b9bfabf3f0675f31235b))

### 🐞 Bug Fixes

* *(genform)* Name a product by its Formulary AltName ([e48354bc](https://github.com/informedica/GenPRES/commit/e48354bced318ebd636d019ec70aa8c690ca984d))
* *(genform)* Fail a virtual row without a route ([902874c2](https://github.com/informedica/GenPRES/commit/902874c20dec4dd5759cf60ccb9fc3ad825f0ff2))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/4a8b3395bc4333efc9350300146e1afcb038cc87..badc37a36fcd9e9a2fffb056ca1bfb9b3811b05a)</small></strong>

## 0.1.2-alpha.50 - 2026-11-09

### 🐞 Bug Fixes

* *(client)* Round doses below 0.1 to the asked precision ([35d063e7](https://github.com/informedica/GenPRES/commit/35d063e732ead87f576530bd59709e211cacd165))
* *(client)* Round the stepped quantity prediction ([075f74ab](https://github.com/informedica/GenPRES/commit/075f74ab39bd153395970315d68a3c02fba20ed9))
* *(client)* Sign an order plan with every order removed ([a7dd5e46](https://github.com/informedica/GenPRES/commit/a7dd5e46e88996e7af7e2db93aa8fbe9800774ad))
* *(client)* Let the user confirm a filled-in value ([1541a371](https://github.com/informedica/GenPRES/commit/1541a371dee96696568272735c5c6ed3ef7ec2d0))
* *(gencore)* Need the gestational age under 28 days ([5207ce8f](https://github.com/informedica/GenPRES/commit/5207ce8f3bb4b4b20c9a69f888f26726ec1935ee))
* *(genform)* Refuse a dose rule value without its unit ([fff93f47](https://github.com/informedica/GenPRES/commit/fff93f47ba3629475c43795ce42f30269e77346e))
* *(genform)* Signal a dose check that cannot be done ([f923e4e3](https://github.com/informedica/GenPRES/commit/f923e4e3ed852e229d2cbf0a96ab9245c2200c1f))
* *(genorder)* Take the large step the client is shown ([57435f13](https://github.com/informedica/GenPRES/commit/57435f1390c796a2822f041c9c6a89218283cfcd))
* *(genorder)* Keep the calculated increment as the large step floor ([73e83def](https://github.com/informedica/GenPRES/commit/73e83def0f82147c955766dae89ada2f2e6e13b7))
* *(genorder)* Widen a rate adjust norm on the orderable ([1dbdb5e8](https://github.com/informedica/GenPRES/commit/1dbdb5e8b2803f039bd3bde54e7a2e6e0a03a3f4))
* *(genorder)* Offer the lists of the other picks on a refusal ([bfa64885](https://github.com/informedica/GenPRES/commit/bfa6488583cb8b74fd2cc75b641af7eeca8f75af))
* *(genorder)* Take an equal min and max concentration as exact ([c01bb621](https://github.com/informedica/GenPRES/commit/c01bb621c6bd6a4c58bedf00cd420f07de49b326))
* *(nkf)* Write a norm dose as a minimum and maximum ([0b4201a3](https://github.com/informedica/GenPRES/commit/0b4201a393015808ef49c855fd8df513c3a79aab))
* *(server)* Pick the single composition of a nutrition slot ([cc8cdc08](https://github.com/informedica/GenPRES/commit/cc8cdc08824c04e744dc369bbfbaecf93f8dd1d2))
* *(server)* Narrow a refused nutrition context to its rule set ([2bbe81cd](https://github.com/informedica/GenPRES/commit/2bbe81cd26a0e92cbe52334636a8f9f2b766d524))
* *(ui)* Keep the prescription line in place under a notice ([1a951dd3](https://github.com/informedica/GenPRES/commit/1a951dd382513a2ed2541580284a6eff0c9090a9))
* *(ui)* Mark the clicked row, not the cell, in list tables ([5e1fdf3e](https://github.com/informedica/GenPRES/commit/5e1fdf3e82d23bc602bf5ae278cebf907e0e3015))
* *(ui)* Mark the card of the open order on small screens ([954dc237](https://github.com/informedica/GenPRES/commit/954dc2376ae9ad2116b0394e7caa541b28509033))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/992df049e9e54e53505df995ca5232e6164311ae..4a8b3395bc4333efc9350300146e1afcb038cc87)</small></strong>

## 0.1.2-alpha.49 - 2026-11-08

### 🚀 Features

* *(api)* Carry the server's post-menstrual age on the wire ([e56c2853](https://github.com/informedica/GenPRES/commit/e56c2853cad5d309db855c7e75cb05dbfb3faf33))
* *(utils)* Add Double.tryParseFinite ([4da3e981](https://github.com/informedica/GenPRES/commit/4da3e98101006dd3439372d99421dd617ecdf411))

### 🐞 Bug Fixes

* *(client)* Report a failed loader or admin request ([cc1e3472](https://github.com/informedica/GenPRES/commit/cc1e34722578ecfae8ab08b954fdb8910d383493))
* *(client)* Drop the patient notice on the formulary ([903cdc85](https://github.com/informedica/GenPRES/commit/903cdc85a488d2e7e4a0e509e1f4a35351c2a046))
* *(gencore)* Reach age limits on the calendar day ([7fcdc041](https://github.com/informedica/GenPRES/commit/7fcdc041af1635cd87dc5c26f056598ec0b9e6eb))
* *(gencore)* Count age months from the birth date ([9c8e58f8](https://github.com/informedica/GenPRES/commit/9c8e58f86b36ce4a5c68438247ce4b6a3f33fb46))
* *(gencore)* Count identified PMA from days lived ([41dac90e](https://github.com/informedica/GenPRES/commit/41dac90ef15787d16faddeedf735ec5ed0c9c229))
* *(gencore)* Count the post-menstrual age from the age in days ([bce21a18](https://github.com/informedica/GenPRES/commit/bce21a1878c5529843026a1554780f2738c98fd0))
* *(gencore)* Read a stored post-menstrual age above 52 weeks ([020f8168](https://github.com/informedica/GenPRES/commit/020f816854a492782655bdd53e013885ffa69fd7))
* *(gencore)* Refuse a normal value that is not finite ([a9af3609](https://github.com/informedica/GenPRES/commit/a9af3609e98d1751c9a27721ca2e5d0e947e9021))
* *(gencore)* Count an identified age as days lived ([b174cfb3](https://github.com/informedica/GenPRES/commit/b174cfb31fb9cc2defcbff8757239d63be0f2ccb))
* *(genform)* Take patient age rules from GenCORE ([975407b0](https://github.com/informedica/GenPRES/commit/975407b0bbc20370777d5ab4607c828babeacabc))
* *(genform)* Check gestational ages without an age ([b1999104](https://github.com/informedica/GenPRES/commit/b19991041485a643a9df3f7c51f826a0b7e5e9c6))
* *(genform)* Find every solution rule without a patient ([1577ab82](https://github.com/informedica/GenPRES/commit/1577ab82c7e82d41de183425278d2d5fecab8bc5))
* *(server)* Keep the exact PMA through the estimate ([144a45b0](https://github.com/informedica/GenPRES/commit/144a45b0686c5694ac846a62ea3b4013d3892639))
* *(server)* Take the patient age on the local date ([02276581](https://github.com/informedica/GenPRES/commit/02276581e864ade7a15fadecb5c6ea9953942a83))
* *(server)* Count patient ages with GenCORE ([ae9f5be9](https://github.com/informedica/GenPRES/commit/ae9f5be9c31d7405aafabf60cef377b6d3a19e48))
* *(server)* Create the patient ages when the EHR data is read ([c342af76](https://github.com/informedica/GenPRES/commit/c342af76ce0410444c105f79909e506a8c37c708))
* *(utils)* Read a float strictly in Double.tryParse ([f0000b56](https://github.com/informedica/GenPRES/commit/f0000b56190fe6963fcfd51000bab087e10a3cea))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1b28bc391abe4fa9d32568c1b7b731e4bd688637..992df049e9e54e53505df995ca5232e6164311ae)</small></strong>

## 0.1.2-alpha.48 - 2026-11-05

### 🚀 Features

* *(api)* Carry the link of an order on the wire ([e12dfb53](https://github.com/informedica/GenPRES/commit/e12dfb53350937f451d1810f0c27e75381a4071b))
* *(client)* Add the nutrition slot lane to the client core ([64848408](https://github.com/informedica/GenPRES/commit/64848408e9696ec37cf161ef9a6011942934222a))
* *(client)* Prescribe a nutrition slot into the plan ([9f611abd](https://github.com/informedica/GenPRES/commit/9f611abd3303b20714dea1c3dc6bc206bf468098))
* *(client)* Prescribe a main order with its linked orders ([1df0c23f](https://github.com/informedica/GenPRES/commit/1df0c23fec9daef995f4101043b4be00fe37583b))
* *(client)* Query the combined nutrition totals ([9cfc2c95](https://github.com/informedica/GenPRES/commit/9cfc2c9561005ea02d56ebca639ded63822291e1))
* *(client)* Take commands on a linked offer ([6461e029](https://github.com/informedica/GenPRES/commit/6461e02986dbbbe60f946e904fb727f4fe4abbce))
* *(client)* Lock a linked group and check its rows ([d5afd184](https://github.com/informedica/GenPRES/commit/d5afd1842be5211495d646f1ff755630fb0865f4))
* *(client)* Compose nutrition in slots outside the plan ([2e37b9e9](https://github.com/informedica/GenPRES/commit/2e37b9e97f91c812b4cb39bc96a03baaf58c5bd4))
* *(client)* Offer linked orders on the workbench and plan ([4442e8aa](https://github.com/informedica/GenPRES/commit/4442e8aa342ee9db4d425e375aaf865a53824b5b))
* *(client)* Remove the plan slots, offers in the answer ([6a84a3c1](https://github.com/informedica/GenPRES/commit/6a84a3c1c9dcc5a2377668440deb87a89c89d242))
* *(genform)* Read the nutrition rule sets from a sheet ([b5c20457](https://github.com/informedica/GenPRES/commit/b5c20457e4fee7940dbe1069bf212f2e7370bde1))
* *(genform)* Read the link rules from the LinkRules sheet ([a56e7f29](https://github.com/informedica/GenPRES/commit/a56e7f29151ce4ad3547ffceefe5d1010466b42a))
* *(genorder)* Link an order to its main order in the plan ([fb359ffd](https://github.com/informedica/GenPRES/commit/fb359ffd6b4b9e9d7983c67d6f8831da85288770))
* *(genorder)* Check order links against the link rules ([ea8b6f71](https://github.com/informedica/GenPRES/commit/ea8b6f71a80fe595c470f7be0634dae3c331ffd1))
* *(server)* Narrow a nutrition context on the order context path ([b5acda19](https://github.com/informedica/GenPRES/commit/b5acda19e183867da4e701a2cab8d3f7e9b7bcd3))
* *(server)* Offer linked orders in the order context answer ([832e27fb](https://github.com/informedica/GenPRES/commit/832e27fb098818f72dfa18278afe290afcebc0c5))
* *(server)* Leave orders that need a main order out of pick lists ([bd51404c](https://github.com/informedica/GenPRES/commit/bd51404c864bf2eb748954bea37029fff8573804))
* *(server)* Add a main order with its linked orders ([fc66f434](https://github.com/informedica/GenPRES/commit/fc66f4341c5aa169231f5df76ac91f42ecabeabd))
* *(server)* Add a totals query over the orders asked for ([9eac0c5e](https://github.com/informedica/GenPRES/commit/9eac0c5e91279cc161a6cdf698f816236353e8f8))
* *(server)* Evaluate a linked offer over its own dose rules ([e0a7c098](https://github.com/informedica/GenPRES/commit/e0a7c098b29a647f8b36f44bc25122a9cab74b28))

### 🐞 Bug Fixes

* *(client)* Report a failed totals request ([c45b4c32](https://github.com/informedica/GenPRES/commit/c45b4c32bb4cafe7c035e527b1ccb4764a3a03de))
* *(client)* Keep an offer's argumentation and recalculation ([3b4722f0](https://github.com/informedica/GenPRES/commit/3b4722f06011ec54f5fcadf073fd812ecf901499))
* *(client)* Print plan and slot orders with combined totals ([3003d358](https://github.com/informedica/GenPRES/commit/3003d3585ddac5d799ea9af31a35396baa7fadb0))
* *(client)* Reset the intake slider after a failed dose ([882f3cb8](https://github.com/informedica/GenPRES/commit/882f3cb8c7023941f7115685814be87fdccf4c6f))
* *(genform)* Fill empty rule set generics from dose rules ([1da40473](https://github.com/informedica/GenPRES/commit/1da40473f2b7e2204bd6996505637a11e2f32c94))
* *(genform)* Match rule set generics by their label ([1fde167d](https://github.com/informedica/GenPRES/commit/1fde167d9d1c3a82b061f78890f5aee32901d9a7))
* *(genorder)* Remove supplements with a feeding removed by link ([c47d1e4d](https://github.com/informedica/GenPRES/commit/c47d1e4dd355770772aab623f9cdfa15958a797c))
* *(genorder)* Match link rules by the order of a context ([782d386b](https://github.com/informedica/GenPRES/commit/782d386b09abe20f098d3e35823ba4ac9c76592b))
* *(server)* Leave out a linked offer with another dose type ([d80470fb](https://github.com/informedica/GenPRES/commit/d80470fb9b6d2899c9810d1f1d096e2ecfb6ff09))
* *(server)* Read the stand-alone dose rules in one read ([86c64473](https://github.com/informedica/GenPRES/commit/86c6447317a151a394ce8a1cb17975435ba00ffb))
* *(server)* List every form again after a clear on an offer ([3d32dc7b](https://github.com/informedica/GenPRES/commit/3d32dc7b697898eed1f5b84b6500a28cc5384338))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/3a5b4f823d1ddc483706d704faff8cb9c07ed276..1b28bc391abe4fa9d32568c1b7b731e4bd688637)</small></strong>

## 0.1.2-alpha.47 - 2026-11-03

### 🚀 Features

* *(server)* Add stub test patients for NEO and ICK ([e52a478d](https://github.com/informedica/GenPRES/commit/e52a478de58528e85123c8cf6b8d3548178df265))

### 🐞 Bug Fixes

* *(server)* Normalise the test launch patient and ages ([ca553c2c](https://github.com/informedica/GenPRES/commit/ca553c2c9fe6a39dbf7f348664ddfe8bb86eedb9))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/650b5952ee98a615ac526e731aafe8d940f379f4..3a5b4f823d1ddc483706d704faff8cb9c07ed276)</small></strong>

## 0.1.2-alpha.46 - 2026-11-03

### 🚀 Features

* *(api)* Carry the products of a component ([1e3db118](https://github.com/informedica/GenPRES/commit/1e3db118f9388e387492d46727f30078f4a25b49))
* *(api)* Say why a rule or a per kg command is refused ([e7bcf5fc](https://github.com/informedica/GenPRES/commit/e7bcf5fcab5c1d6ef4ace78065366630ce4acf98))

    The prescribing page says when the dose rules need a weight, or a
    weight and a height, that the patient does not have, and the dose
    dialog says when a change to a dose per kg or per m2 is refused because
    the order has none.
* *(api)* Say why a drug without a diluent is refused ([93afed24](https://github.com/informedica/GenPRES/commit/93afed24911067651c325fa9d7e2b49c11a0f294))
* *(client)* The intent policy says which field offers a recalculation ([57b514c1](https://github.com/informedica/GenPRES/commit/57b514c1d45d1ffdfec98e8db64072398002cbc9))
* *(client)* Prescribe for an adult without weight or height ([d93bec09](https://github.com/informedica/GenPRES/commit/d93bec09d3c24f516f374798de0b75f7f30257ac))
* *(client)* Mark a patient as an adult ([b6588472](https://github.com/informedica/GenPRES/commit/b6588472b94dc03748b6d93e5965ba523e4db0f1))
* *(client)* Clear workbench on new patient data ([f5c7198a](https://github.com/informedica/GenPRES/commit/f5c7198ab3a939effbf36e3000463df96ecaf6ff))
* *(client)* Remove the lock on orders in the plan ([448cac54](https://github.com/informedica/GenPRES/commit/448cac540971a2bcbf5d6be82877a6580308a4d0))
* *(client)* Ask before starting a new patient ([aa827bec](https://github.com/informedica/GenPRES/commit/aa827becd8a73c4e8e8bd944aa97c66bb301a080))
* *(client)* Warn at signing when the EHR moved on ([ab18e948](https://github.com/informedica/GenPRES/commit/ab18e9484faf0c1da62870c980de3629a6fce07c))
* *(client)* Let patient data change with orders ([b5f1f107](https://github.com/informedica/GenPRES/commit/b5f1f1072b9739354fba231c526db90ecc626ba1))
* *(client)* Follow the data at a version opened ([fe9dec32](https://github.com/informedica/GenPRES/commit/fe9dec320cbf70b12dc6804a285703383170633b))
* *(client)* Hold the plan until it follows the data ([2764a268](https://github.com/informedica/GenPRES/commit/2764a268b312486110c581bd33f15b67410ea692))
* *(genform)* Mark a patient as an adult ([dddba8d7](https://github.com/informedica/GenPRES/commit/dddba8d7c5674e5f24e73dd93cbc33ed732cada9))
* *(genform)* Warn on inverted limits and missing diluents ([0a1ed62b](https://github.com/informedica/GenPRES/commit/0a1ed62b43215cf379ba2f38d7e8bfd65615d139))
* *(genform)* Tell whether a rule can be prescribed ([a9a1b0a1](https://github.com/informedica/GenPRES/commit/a9a1b0a14e53582aa8a961fbbbc25ea09d32e499))

    A selected rule can be checked for whether the patient has the weight
    or BSA its per kg or per m2 bounds need. Per kg limits are adjusted for
    a patient with a weight and no height, and the component pick applies
    without a weight or a height.
* *(genform)* Warn at load for undilutable solution rules ([8c818c54](https://github.com/informedica/GenPRES/commit/8c818c541487634ddbf65d051a633a703f479cff))
* *(genform)* Warn for an unbounded dose count ([6ceba3a1](https://github.com/informedica/GenPRES/commit/6ceba3a1cd01a976884b89f8c3a1b1137a95c79d))
* *(genform)* Warn about products without a Divisible ([019a0a1d](https://github.com/informedica/GenPRES/commit/019a0a1da735ee5d0a4590c09262d5aa3a10daa8))
* *(genorder)* Carry the products of a component ([651cbd6f](https://github.com/informedica/GenPRES/commit/651cbd6f60afff8e76647ac0e6135176a2200248))
* *(genorder)* Write and read a medication as YAML ([9fc2116b](https://github.com/informedica/GenPRES/commit/9fc2116b4069c9c0518fa6baf521206b90ffbb99))
* *(genorder)* Add the order variable helpers of the order program ([8b90866a](https://github.com/informedica/GenPRES/commit/8b90866a1ea31166f08234177db78221335cff53))
* *(genorder)* Which variables the kept variables determine ([7c6d599a](https://github.com/informedica/GenPRES/commit/7c6d599abb45a73b0db0b25682b0d945a6498710))
* *(genorder)* Add the types of the order program ([24b96e9a](https://github.com/informedica/GenPRES/commit/24b96e9ad6bd03626321f20156ec7ea30047ed1e))
* *(genorder)* Select and set back an order variable by reference ([f7684b1c](https://github.com/informedica/GenPRES/commit/f7684b1c71fefeff82be878627bb4816e327bb4c))
* *(genorder)* Run an order action as a list of effects ([5d6b354b](https://github.com/informedica/GenPRES/commit/5d6b354b52ebc0d8ceea55f3bc71d5467bb825f7))
* *(genorder)* The step recipes of the order program ([9aa8083f](https://github.com/informedica/GenPRES/commit/9aa8083fddf141cc3ab2412dc12a1bd128b7504a))
* *(genorder)* The recalculation kinds of the order program ([2686b2a3](https://github.com/informedica/GenPRES/commit/2686b2a369284dec79336b6bdb23b84e361dca3e))
* *(genorder)* Set an order value through the order program ([9a2b888c](https://github.com/informedica/GenPRES/commit/9a2b888cf858fcfa1d08d567ae32305ba947fb61))
* *(genorder)* The item concentrations of a component per product ([58167c24](https://github.com/informedica/GenPRES/commit/58167c247f7f22958b33db03ec6a024154b451af))
* *(genorder)* Solve an order per combination of concentrations ([4b3ba2c2](https://github.com/informedica/GenPRES/commit/4b3ba2c24e5d031bdf7c5475f44d00f7b511e02a))
* *(genorder)* Offer only the rules that can be prescribed ([65ff8f44](https://github.com/informedica/GenPRES/commit/65ff8f44cd9c6f583fcd41470e8bad2aea8ee7c8))

    The order context offers only the rules that can be prescribed for the
    patient: a rule whose per kg or per m2 bounds need a weight or a BSA
    the patient does not have is not offered.
* *(genorder)* Select rules for an adult or a weight ([41438187](https://github.com/informedica/GenPRES/commit/41438187e8eba72873100e4f98194afab2740f2b))
* *(genorder)* Show when an order has no preparation ([967b23a7](https://github.com/informedica/GenPRES/commit/967b23a7eabbd4d9848bbf9a74fdbc183271271b))
* *(genorder)* Split a rule per product Divisible ([c28d1ffb](https://github.com/informedica/GenPRES/commit/c28d1ffbbbefaf328098c9f6ff4f0158e3130e47))
* *(genorder)* Recalculate an order on a new weight ([66193f34](https://github.com/informedica/GenPRES/commit/66193f3472445d385c02dfd3da7279f3c3b5ddd9))
* *(genorder)* Check the rules on new patient data ([df6dba26](https://github.com/informedica/GenPRES/commit/df6dba26a87367eabb772cf34165d1a1b6059a13))
* *(server)* Prescribe for an adult without weight or height ([d944ea5d](https://github.com/informedica/GenPRES/commit/d944ea5dd46e4944cb5c7c5c82e36d6d81a8a3c5))
* *(server)* Hold the adult mark for a resume ([92f36b05](https://github.com/informedica/GenPRES/commit/92f36b057234aab0bcc3a0a545ab7707977233b7))
* *(server)* Follow new patient data in the plan ([c5885f40](https://github.com/informedica/GenPRES/commit/c5885f40ee8e3d55520674ebf4ce5d1066d5254b))
* *(utils)* Write and read a BigRational as exact text ([19df2941](https://github.com/informedica/GenPRES/commit/19df2941f6f5cb3e56289dc71e171f87b14e3e15))

### 🐞 Bug Fixes

* *(client)* Keep the order and picks on a refused change ([0de6430a](https://github.com/informedica/GenPRES/commit/0de6430af0607eddfe6b8a8c7ce21d6bd360d24f))
* *(client)* Keep a refused selection on its scenario ([fd7d7894](https://github.com/informedica/GenPRES/commit/fd7d7894bc0fe860c85fc6a025630840d10082ab))
* *(client)* Show the running time as a range ([3b986131](https://github.com/informedica/GenPRES/commit/3b9861318c812dea6e5493e217c039f3f03641c9))
* *(client)* A recalculated field shows loading until its answer ([4afb87aa](https://github.com/informedica/GenPRES/commit/4afb87aa86abea6a8067b23f54d6c4298b71d13d))
* *(client)* Show the dose itself when no dose per kg ([74eb82c1](https://github.com/informedica/GenPRES/commit/74eb82c187e550742bcc6a1303b45c96ace7ab1d))
* *(client)* Make the data notice a choice ([fbb251cf](https://github.com/informedica/GenPRES/commit/fbb251cf29871bd7e99fc34f6f67f2fd57fa9b9d))
* *(client)* Show estimates in the data notice ([53f9e8b2](https://github.com/informedica/GenPRES/commit/53f9e8b2bd63e3fb8947520af3baa21dd82a22f2))
* *(client)* Hold off every false inactive-tab answer ([110bbc28](https://github.com/informedica/GenPRES/commit/110bbc2806a55a9a0ecce8794d38ed99c037d0f7))
* *(client)* Retry a failed patient data update ([a6d2515f](https://github.com/informedica/GenPRES/commit/a6d2515f122fc5b8b56e7b1389b63cf89f1f5b82))
* *(client)* Send no page request for a new patient clear ([6ea2a906](https://github.com/informedica/GenPRES/commit/6ea2a9064c83d2a5dfac5c80384a510273c61cd4))
* *(client)* Count orders moved by new data as changed ([375e8a13](https://github.com/informedica/GenPRES/commit/375e8a139879f7d4d8509b2f82a23b1b09ec4ab5))
* *(client)* Keep a locked order locked everywhere ([e5f6d7b4](https://github.com/informedica/GenPRES/commit/e5f6d7b40515d72c7710c3599c5d21db4ca1bdda))
* *(client)* Empty the workbench once the order lands ([3fade47a](https://github.com/informedica/GenPRES/commit/3fade47ad7aa720d60e77e5b8dd8239a011eb011))
* *(gencore)* Count 12 months of an age as one year ([e1aa1bb2](https://github.com/informedica/GenPRES/commit/e1aa1bb2c52597fa749d74e5bba69137bad2aee6))
* *(gencore)* Reject a range no value fits ([2b970943](https://github.com/informedica/GenPRES/commit/2b9709431fb297c244e44b9391659b3463ce02c5))
* *(genform)* Select renal rules for a patient without an age ([95cea9e1](https://github.com/informedica/GenPRES/commit/95cea9e14fa11eece85d55d1a58159b003e47593))
* *(genform)* Let absolute renal bounds win ([f5efa607](https://github.com/informedica/GenPRES/commit/f5efa607a06fb8ecf813593e47c5b2a816ebedef))

    Under an absolute renal reduction the renal rule's bounds replace the
    dose rule's, also when they are higher, as for hyper clearance. The
    dose rule's other bounds stay, moved to the renal bound when they
    conflict, so a dose no longer loses its maximum to a renal rule. A
    renal rule for a reduced kidney function that raises a maximum is
    reported when the sheets load.
* *(genform)* Adjust at a per kg renal bound's weight ([3fb7cefa](https://github.com/informedica/GenPRES/commit/3fb7cefa76c79d6ac1759ed289d33d717ee820f9))
* *(genform)* Apply a renal bound at its own measurement ([77d7a7b6](https://github.com/informedica/GenPRES/commit/77d7a7b68eca047da4413b62b644150597264937))
* *(genform)* Keep the tighter converted renal bound ([d1cef0c2](https://github.com/informedica/GenPRES/commit/d1cef0c2967f04598118ac8022321a5e2a197565))
* *(genform)* Refuse rules that mix adjust units ([f79f1000](https://github.com/informedica/GenPRES/commit/f79f1000f0ad81df2a1e0d0224c8b9b9209fa94e))

    A dose rule whose rows do not share one adjust unit, or that has a per
    kg or per m2 value without an adjust unit, is refused when the sheet is
    loaded, with a message naming the rule. A rule restricted to a BSA
    range is no longer selected without a BSA.
* *(genform)* Refuse renal rules that mix adjust units ([5522a53e](https://github.com/informedica/GenPRES/commit/5522a53eaecdd4768625c41624c49f0909bdd630))

    A renal rule that mixes per kg and per m2 bounds, or has a per kg or
    per m2 value without an adjust unit, is refused when the sheet is
    loaded; the dose rules it applies to are left out with it, with a
    message naming the renal rule.
* *(genform)* Check the form limit for a measurement ([0211bb17](https://github.com/informedica/GenPRES/commit/0211bb17e0db8c7ecf29fd293ba5914bef5557b9))
* *(genform)* Count 12 months of an age bound as a year ([6545e300](https://github.com/informedica/GenPRES/commit/6545e300e1439e9c6fccd148bebcf237202f1297))
* *(genform)* Remove the norm columns of the renal rules ([e656dab3](https://github.com/informedica/GenPRES/commit/e656dab38a168fbad46b2ea8263c1d2ba052e851))
* *(genform)* Match undilutable solution rules by department ([aad4ddc6](https://github.com/informedica/GenPRES/commit/aad4ddc605654d62b5d0045ae73dd4510754bd5e))
* *(genform)* Count solution limits as a preparation bound ([a124e03d](https://github.com/informedica/GenPRES/commit/a124e03d4547d94e40b0bf3a48cd480483a1819d))
* *(genform)* Require a positive concentration bound ([805ae098](https://github.com/informedica/GenPRES/commit/805ae098fae911121ab65fc72c166ca3d7550a52))
* *(genform)* Warn when two solution rules compete ([932ecf28](https://github.com/informedica/GenPRES/commit/932ecf28cfe305c0fa7dd3e7ea3061f4242b1f82))
* *(genform)* Warn only for a patient that exists ([7abc58ea](https://github.com/informedica/GenPRES/commit/7abc58eadb9d73983e356a3350930914b4642d8e))
* *(genorder)* Offer reachable rounded dose values ([be6e047b](https://github.com/informedica/GenPRES/commit/be6e047b81165da322412c2ffe0b82e4d97c4374))
* *(genorder)* Tie item concentrations to the component share ([b3d654c8](https://github.com/informedica/GenPRES/commit/b3d654c890e66dd30224c97a532e5faa64c819cc))
* *(genorder)* Report a pick that cannot be solved ([9743852a](https://github.com/informedica/GenPRES/commit/9743852aedba8d601b0d187b04a10740389a1331))
* *(genorder)* Solve item concentrations by share ([def801ea](https://github.com/informedica/GenPRES/commit/def801eaec3d3b5401d80bb0950b2353f9d6ed81))
* *(genorder)* Keep products when calculating ([be379560](https://github.com/informedica/GenPRES/commit/be379560e716d6bb2c12fe057f8dcc64151e6b78))
* *(genorder)* Pair item strengths by product ([158f6a42](https://github.com/informedica/GenPRES/commit/158f6a428c1cf03fd501d3341e080d97169dbf8c))
* *(genorder)* Cap the rounded steps ([adfff2f2](https://github.com/informedica/GenPRES/commit/adfff2f2a081574d708c7e3dd7d95a2035960c3e))
* *(genorder)* Give the rate after the dose quantity ([12629d6d](https://github.com/informedica/GenPRES/commit/12629d6d47aa11471a06bef837e5dcf0496e1c07))
* *(genorder)* Give a missing medication value an error ([7f027a9d](https://github.com/informedica/GenPRES/commit/7f027a9dcdd1f2949df64d06593272beec030a94))
* *(genorder)* Refuse a product without an id ([b65ee470](https://github.com/informedica/GenPRES/commit/b65ee47069db5f5a018342fdc9fb2a425d1efd54))
* *(genorder)* Dose total by rate for continuous only ([fae43ae3](https://github.com/informedica/GenPRES/commit/fae43ae351e415e50d146f5de9810c7f4b1a8640))
* *(genorder)* Stop offering undiluted IV orders ([154c12a4](https://github.com/informedica/GenPRES/commit/154c12a4b722762cf25c595cdf2a3ff9dd13ed52))
* *(genorder)* Swap the value caps of a timed order ([7d82edda](https://github.com/informedica/GenPRES/commit/7d82edda204949328dafb4b4e82e20bf4166ed55))
* *(genorder)* Select from a large range without listing it ([5aad6191](https://github.com/informedica/GenPRES/commit/5aad6191f3b7c936ccd00f646eee94ae03df7b7a))
* *(genorder)* A failed effect keeps the order it ran on ([b3d88d03](https://github.com/informedica/GenPRES/commit/b3d88d03e579738b596d948bbe2e475736066758))
* *(genorder)* Match component names in any case in a step ([45a6f80d](https://github.com/informedica/GenPRES/commit/45a6f80d6b70656a21bf559397574de257426d5d))
* *(genorder)* A recalculation changes what depends on the field ([3e36bafb](https://github.com/informedica/GenPRES/commit/3e36bafbb4bf44c801d4177e8e42bbf38abe381d))
* *(genorder)* Creation writes the order and dose counts ([ec44803f](https://github.com/informedica/GenPRES/commit/ec44803fec0fed7059401effafe94270a1c5b64a))
* *(genorder)* Set the dose count when the rules give none ([781f6527](https://github.com/informedica/GenPRES/commit/781f6527fb6022949db8dd4d651f091903a98625))
* *(genorder)* Offer only values a complete order reaches ([27bd91e2](https://github.com/informedica/GenPRES/commit/27bd91e21a7e951d1a369d0b94f29ccc56b9f2b5))
* *(genorder)* Drop a value only when a failed solve proves it ([e0c6e471](https://github.com/informedica/GenPRES/commit/e0c6e471e2ca44e94efb2aa2b54bb714dec68516))
* *(genorder)* Run whole when a stepped range cannot be listed ([0c2c636b](https://github.com/informedica/GenPRES/commit/0c2c636b502f8556faf90870e049a5d954ffa21a))
* *(genorder)* Refuse per kg commands and unusable picks ([c2aaf06a](https://github.com/informedica/GenPRES/commit/c2aaf06af7e4b5f3f3abb4c48cbbb926f5f3ec47))

    The dose dialog shows the per kg fields, and the printed order the
    per kg doses, also for a rule whose per kg and absolute limits overlap.
* *(genorder)* Use a solution dose fraction as 1 / x doses ([561e142c](https://github.com/informedica/GenPRES/commit/561e142cff2f5afeb3e66469dae2f1fb931b2f9d))
* *(genorder)* Keep the minimum solution volume ([fbdc88fa](https://github.com/informedica/GenPRES/commit/fbdc88fa216d901e79bd2058ac70d017653b2095))
* *(genorder)* Compare divisibility in unit groups ([b9a90fcf](https://github.com/informedica/GenPRES/commit/b9a90fcf2eb0dba396f8eb2fb79fe9f73606ce49))
* *(genorder)* Match a pick in each component limit ([58605e1d](https://github.com/informedica/GenPRES/commit/58605e1dd548dbf840040bbab7f09165f85e3a0e))
* *(genorder)* Refuse mixed component unit groups ([5e234aff](https://github.com/informedica/GenPRES/commit/5e234affa39a45f9709a667d5dc16093351e671f))
* *(genorder)* Refuse a dropped pick in the plan ([83589144](https://github.com/informedica/GenPRES/commit/83589144f54847ab72a6b3bbb00f1481c52d1549))
* *(genorder)* Take patient limits from the current rule ([2a5ae404](https://github.com/informedica/GenPRES/commit/2a5ae4047483486477276af95ca9ec8801ceeda8))
* *(gensolver)* Combine increments by lcm ([3f76a5b5](https://github.com/informedica/GenPRES/commit/3f76a5b5d7773ecec443ebd847a8a726f6159127))
* *(gensolver)* Compare divisors on base values ([9e75a944](https://github.com/informedica/GenPRES/commit/9e75a9447b0e52ef892df380be9b5cfd6aaf7c7d))
* *(gensolver)* Evaluate solved equations ([f953d483](https://github.com/informedica/GenPRES/commit/f953d483fa812afa5129d75efbf59eb831a8c7e6))
* *(gensolver)* Count a range with two increments exactly ([aa4092e2](https://github.com/informedica/GenPRES/commit/aa4092e2f924eb8d2568ffc7d5fca9c168c3e0b6))
* *(gensolver)* Error on a sum with mismatched units ([af711d9d](https://github.com/informedica/GenPRES/commit/af711d9d0df48234fb907cab76cb5742045d2b35))
* *(gensolver)* Error on a skipped mismatched-unit sum ([7a8630cd](https://github.com/informedica/GenPRES/commit/7a8630cd0bc5895c7349400952ce71b6fb7d56d5))
* *(mcp)* Say why an order context is refused ([67800f0f](https://github.com/informedica/GenPRES/commit/67800f0fd4c8036e2d4a6a4c0eb8890cda8ad349))
* *(server)* Refuse a null adult mark ([d4ab1d0f](https://github.com/informedica/GenPRES/commit/d4ab1d0fbf53f8631bd5dc2d91638e7552bb54d0))
* *(server)* Stop reading the age from the session ([b8e41453](https://github.com/informedica/GenPRES/commit/b8e41453a576f79be20bf2b683ffcc275ff90338))
* *(server)* Remove the session measurements ([3c548660](https://github.com/informedica/GenPRES/commit/3c548660fbe4634e8e5da67d4c80d831d45104dd))
* *(server)* Tell and refuse a tab that is not active ([55fb8bf0](https://github.com/informedica/GenPRES/commit/55fb8bf09c3ae9219355a4656cfbbcdaa16fedec))
* *(utils)* Read a long decimal exactly ([8434146b](https://github.com/informedica/GenPRES/commit/8434146b9fef6195c9175b737430f4f0184a5b65))

### ⚡ Performance Improvements

* *(genorder)* Solve without the adjust equations when unused ([6a4c56f5](https://github.com/informedica/GenPRES/commit/6a4c56f5b389905c6b084f77dc8fc3e9239ee678))

    An order without a per kg or per m2 limit is solved without the
    equations of its adjusted doses, which roughly halves its solve time.

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/95425d4fd991b233399fed20924b12278ad8d37a..650b5952ee98a615ac526e731aafe8d940f379f4)</small></strong>

## 0.1.2-alpha.45 - 2026-10-10

### 🚀 Features

* *(client)* Three-letter url keys and page codes ([bd799f0b](https://github.com/informedica/GenPRES/commit/bd799f0b75109cc7cc9b7802a74fe03001357e01))

### 🐞 Bug Fixes

* *(client)* Keep loaded data shown while asked again ([4ce16c39](https://github.com/informedica/GenPRES/commit/4ce16c39b2f13ef09344f2fe2b7d77cb9187c589))
* *(client)* Send the same patient data only once ([6f025308](https://github.com/informedica/GenPRES/commit/6f025308f09e70b90a90d0221693fed9ad2d3378))
* *(client)* Let the alert snackbar close itself ([0e132524](https://github.com/informedica/GenPRES/commit/0e132524b2a940ca0bb16786044a1d14d7f391cb))
* *(client)* Render the language menu as a component ([db2f4fa5](https://github.com/informedica/GenPRES/commit/db2f4fa53d15d7efe2586a3e9fe006501aaa1eb9))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/40ae022de8afac1acd5240df29c6d36c6a4d1014..95425d4fd991b233399fed20924b12278ad8d37a)</small></strong>

## 0.1.2-alpha.44 - 2026-10-09

### 🚀 Features

* *(client)* Link the TPN intake slider to the dose ([16d415f1](https://github.com/informedica/GenPRES/commit/16d415f10e5acb8a3956b859cc824ce1b39f8b9f))
* *(client)* Detect changed totals items ([1a2622f9](https://github.com/informedica/GenPRES/commit/1a2622f9294257415b2e0a4dc7306514bd5cd6b9))
* *(client)* Send a patient change as one command ([1ae5e86a](https://github.com/informedica/GenPRES/commit/1ae5e86a74927854a18b67609d732af587d0d55c))
* *(client)* Split the patient and plan refreshes ([23ca180f](https://github.com/informedica/GenPRES/commit/23ca180f3f202f03954c67854ff81ba46ea63373))
* *(client)* Clear the workbench at the prescribe click ([1de7c792](https://github.com/informedica/GenPRES/commit/1de7c79240d098b81679f4d8b93d0d2ac9887b36))
* *(client)* Leave the Session when the url moves on ([d07c1789](https://github.com/informedica/GenPRES/commit/d07c1789227a17753a3ad82d548c15d98bfe65d7))
* *(client)* Start over on a url with a patient ([6198bf50](https://github.com/informedica/GenPRES/commit/6198bf50871cd4977e77084a4fd9dfadcd300da3))
* *(client)* Open a launch url after the close ([4fc051a2](https://github.com/informedica/GenPRES/commit/4fc051a2f6c4e4f95494450adee587e0cf393bc5))
* *(client)* Send the argumentation at the dialog's own close ([4e3b4387](https://github.com/informedica/GenPRES/commit/4e3b438786c87ca45dc8f7a0c21b962bac44eab5))
* *(client)* Take the guards out of the machines ([f250b006](https://github.com/informedica/GenPRES/commit/f250b006a5528dabe7fcad43abe78e9e7607bc6c))
* *(genorder)* Show the access of a scenario ([8a46cc48](https://github.com/informedica/GenPRES/commit/8a46cc4848b9aad50feea2fa3d76de7fe4a0b505))
* *(genorder)* Set TPN dose quantity by percentage ([7427b060](https://github.com/informedica/GenPRES/commit/7427b06069ec196ac6f6b5b7ceee1d5cee5af3e7))
* *(server)* Wire TPN dose quantity percentage ([5a2476ef](https://github.com/informedica/GenPRES/commit/5a2476ef1e4fe3cddeef34ee53d656afc9eb089e))
* *(server)* Add the patient change command ([f1efa9d3](https://github.com/informedica/GenPRES/commit/f1efa9d37c5a0703120fb8a19128a1d7e40b24ab))
* *(ui)* Put nutrition after prescribe in the menu ([200c09e7](https://github.com/informedica/GenPRES/commit/200c09e7a9d25810578d922108178c5a38ca1b96))
* *(ui)* Put the filter before the search above lists ([2e0ad22a](https://github.com/informedica/GenPRES/commit/2e0ad22a9de2b510e638670817180885817f1ae8))
* *(ui)* Align the TPN panel in three columns ([e119906a](https://github.com/informedica/GenPRES/commit/e119906a23a9db9e1133c5c87ca359ffcdc21998))
* *(ui)* Light up changed totals ([50b66049](https://github.com/informedica/GenPRES/commit/50b6604920b38f1954ce8e08013c7831a843ff6d))
* *(ui)* Light up the changed value only ([b9f62e49](https://github.com/informedica/GenPRES/commit/b9f62e494e1f23d1a76adeaa0c8124a8c4c92311))

### 🐞 Bug Fixes

* *(api)* Leave the order when a target is missing ([cfbaa469](https://github.com/informedica/GenPRES/commit/cfbaa469ec598563a234c40300a020d3c7fd06b7))
* *(api)* Find an item in every same-named component ([3fd54174](https://github.com/informedica/GenPRES/commit/3fd54174229ec0824e7332f6d245a655ff0cba28))
* *(api)* Keep the plan's own context for the argumentation ([9d1b7b93](https://github.com/informedica/GenPRES/commit/9d1b7b939d5b351e3d943a9cf0bc09f2cb66ce37))
* *(client)* Hold the orders during a patient change ([12e5fd08](https://github.com/informedica/GenPRES/commit/12e5fd087e3c3e7000b99996f1dc1eb384562e76))
* *(client)* Keep a seed's choices out of the trail ([c2372ce0](https://github.com/informedica/GenPRES/commit/c2372ce078bd1e6ec62c0727b4cdeccd70aed37f))
* *(client)* Hold back a patient without measures ([19f9d037](https://github.com/informedica/GenPRES/commit/19f9d037bae9546f5027f248b50c7765217e747f))
* *(client)* Send a field's arrow clicks as one command ([d91abfe1](https://github.com/informedica/GenPRES/commit/d91abfe1656e6de025a940c9f8c7121a6f0594ae))
* *(client)* Let a reset go on its first click ([af70c90e](https://github.com/informedica/GenPRES/commit/af70c90e6dcf07a846d87485cb33c811da85dcda))
* *(client)* Disable the lists during a request ([ae7fc412](https://github.com/informedica/GenPRES/commit/ae7fc412f111d726defd0ca3159be87904ed629b))
* *(client)* Sync the pages on the workbench answer ([c75c0b94](https://github.com/informedica/GenPRES/commit/c75c0b94e44d3f9b53e9b981471b41c58ab43a61))
* *(client)* Let a failed start-up load hold nothing ([11db44a0](https://github.com/informedica/GenPRES/commit/11db44a08caa058ce25da6d6914f15e536ec0975))
* *(client)* Hold a nutrition field's timed step during a request ([07044302](https://github.com/informedica/GenPRES/commit/070443020e7583cdc3eb6bbdd09642e35b1ae40c))
* *(client)* Hold the application until it has started ([5fb7631d](https://github.com/informedica/GenPRES/commit/5fb7631d14f495d97f683114d10083ab0b2cfc7a))
* *(client)* Start a patient's follow-ups in its own update ([299352dd](https://github.com/informedica/GenPRES/commit/299352ddc3873cdc4beea36325a3b2f8312b77bd))
* *(client)* Run follow-ups before waiting messages ([c0036efe](https://github.com/informedica/GenPRES/commit/c0036efe25461065f87500d6cec5c1c64a24e1d8))
* *(client)* Clear the interactions at a start-over ([5cc7ecd7](https://github.com/informedica/GenPRES/commit/5cc7ecd79cf57be2b24785bfbfe555555a38adf3))
* *(client)* Keep a launch opened again while it runs ([cfa60960](https://github.com/informedica/GenPRES/commit/cfa609604a934362e95575926650797aa6ae6d9f))
* *(client)* Keep the first step click on a plan cell ([488f9219](https://github.com/informedica/GenPRES/commit/488f9219f8aed3339397e864e15d176857ead399))
* *(client)* Read the count on every Nutrition render ([9f3ff185](https://github.com/informedica/GenPRES/commit/9f3ff185e6b3a6d9e956eb430ea6cc823d323580))
* *(client)* Hold the session gate for a submission ([cf72e106](https://github.com/informedica/GenPRES/commit/cf72e106d237d0c852f0a5385f1c5ed311f967f5))
* *(genorder)* Keep rule maxima in TPN percentage ([26cf572f](https://github.com/informedica/GenPRES/commit/26cf572f927ee09ef2047f5075d0e1f0f9233c25))
* *(genorder)* Apply Div to the orderable dose quantity ([72375f66](https://github.com/informedica/GenPRES/commit/72375f663bca9bb38cc47647dac567365121e19c))
* *(genorder)* Free the time on a TPN percentage ([e83d7a12](https://github.com/informedica/GenPRES/commit/e83d7a12db72abe494307f9dd9c8ec884f94bbaf))
* *(genorder)* Settle what the nutrition narrowing leaves open ([9ae1de8a](https://github.com/informedica/GenPRES/commit/9ae1de8a55f4f2abc6b3c244563bd7d44c4f065d))
* *(mcp)* Make tool parameters optional in the SDK schema ([39a18fad](https://github.com/informedica/GenPRES/commit/39a18fad611515ec17ba037df658079f918dab9f))
* *(server)* Keep estimates and formulary patient ([534b9b56](https://github.com/informedica/GenPRES/commit/534b9b56c5a3cad65ccbf9b37b9e63d6ccb9c75b))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/3fcaa90c618aeffac24a35ca1c13605ad1b2a9e7..40ae022de8afac1acd5240df29c6d36c6a4d1014)</small></strong>

## 0.1.2-alpha.43 - 2026-10-01

### 🚀 Features

* *(ui)* Lay out nutrition components as fixed rows ([6f5c2211](https://github.com/informedica/GenPRES/commit/6f5c22114d7a09a43ae2fcfb99c0b429bd97d264))
* *(ui)* Rework the TPN slot layout ([74987d39](https://github.com/informedica/GenPRES/commit/74987d394cdb02c982e8b0b8791b99f376a6c991))
* *(ui)* Add the TPN toolbar with intake slider ([75cfec58](https://github.com/informedica/GenPRES/commit/75cfec585b26dc22c5b11a84be788375a938d96b))

### 🐞 Bug Fixes

* *(client)* Decide a reopen once, on its answer ([e247b9a0](https://github.com/informedica/GenPRES/commit/e247b9a08c252ec038e7aec01566dad4a810aeb1))
* *(client)* Draw the placeholder in the select ([7afa53e4](https://github.com/informedica/GenPRES/commit/7afa53e47ec6dfd7c38a83190006d26d64fba420))
* *(client)* Let go of the reopened order on restore ([5ff33c7e](https://github.com/informedica/GenPRES/commit/5ff33c7e5e2b5669fee8e0869b36d02b530eb0f1))
* *(genform)* Match the patient's department in the rule lookup ([3ca280b7](https://github.com/informedica/GenPRES/commit/3ca280b75f9ac1bb25bdf50f15428f2981890aec))
* *(genform)* Keep the department check for a department-only patient ([fbde4987](https://github.com/informedica/GenPRES/commit/fbde49876dac5e76fd6537453b6bf4dce2d68f7c))
* *(genorder)* Log errors when rules cannot be read ([a3421fe7](https://github.com/informedica/GenPRES/commit/a3421fe7a8e1196855d49f17924442012da82c84))
* *(genorder)* Ask the refusal's picks in the patient's department ([33681800](https://github.com/informedica/GenPRES/commit/33681800ab109bfe1f53c70c12c5c37e7d317b6d))
* *(ui)* Fit nutrition component rows to their columns ([be67c4c3](https://github.com/informedica/GenPRES/commit/be67c4c32271b639580b6f7a558122c711d29f1a))

### ⚡ Performance Improvements

* *(genorder)* Filter prescription rules once in getRules ([d35160ea](https://github.com/informedica/GenPRES/commit/d35160eaabd6e91d690737c38f50c350e98d025f))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/0add03f7018a2d3c5a866615f45553f8450f6b54..3fcaa90c618aeffac24a35ca1c13605ad1b2a9e7)</small></strong>

## 0.1.2-alpha.42 - 2026-09-30

### 🐞 Bug Fixes

* *(mcp)* Height in filter options, refusals as tool errors ([e48a66fc](https://github.com/informedica/GenPRES/commit/e48a66fc53daca52bb788ef9ba6d96383a3cc920))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/e01baa5b1c46e67bc83197c4594f06064b11e75f..0add03f7018a2d3c5a866615f45553f8450f6b54)</small></strong>

## 0.1.2-alpha.41 - 2026-09-30

### 🚀 Features

* *(api)* Script that updates the localization snapshot ([8c140d1c](https://github.com/informedica/GenPRES/commit/8c140d1c5d9a000efc6603b96212e02fe05bec4b))
* *(api)* Print the localization TSV to paste over the sheet ([8a46ecbb](https://github.com/informedica/GenPRES/commit/8a46ecbbb39c9ed5abc280de054552fdfb70e468))
* *(api)* Localization script carries every locale column ([5d54650f](https://github.com/informedica/GenPRES/commit/5d54650f7f8479dfc025b1baa58798c425cba232))
* *(api)* The localization file is the source, checked by script ([fc43cf62](https://github.com/informedica/GenPRES/commit/fc43cf62fe9ee3ef6729ee4adaab24f613505a21))
* *(client)* Add Elmish debugger when logging is on ([f05c7064](https://github.com/informedica/GenPRES/commit/f05c7064bae2630e28a36d94336c7734e261b97a))
* *(client)* Draft the readable trail of the machines ([406cd00c](https://github.com/informedica/GenPRES/commit/406cd00c8328f90a0ae15d0b45124dff792a557a))
* *(client)* Add the readable trail of the machine steps ([17be582a](https://github.com/informedica/GenPRES/commit/17be582a23a4afcb32f449c1e503855ff2bb4d66))
* *(client)* Log the trail of the machine steps ([0b5e4c63](https://github.com/informedica/GenPRES/commit/0b5e4c633ad21de098dddf2be4aa7e1986341a5c))
* *(client)* Log the order dialog's steps in the trail ([95389354](https://github.com/informedica/GenPRES/commit/9538935491439e9ebf278502d1b24ae184b840e0))
* *(client)* Log the nutrition slot's steps in the trail ([bda51019](https://github.com/informedica/GenPRES/commit/bda51019fc93e84b40b73bf208cd6706794b42c2))
* *(client)* Show a scenario's picks in the trail ([ff5f4596](https://github.com/informedica/GenPRES/commit/ff5f4596d1fa9553fd66b6d3ff5501d344951e33))
* *(client)* Log the field events in the trail ([01b0e3a3](https://github.com/informedica/GenPRES/commit/01b0e3a3822c33eed560dd267c5e532942ae3b06))
* *(client)* One readiness rule for the patient draft ([bb2a2874](https://github.com/informedica/GenPRES/commit/bb2a2874ff33fd7dd83b53a5ef877b9a64b70a93))
* *(client)* The patient notice on the lists, no spinner ([532e8380](https://github.com/informedica/GenPRES/commit/532e8380ea7834295c8bde3953cd89a9436f47f8))
* *(client)* The patient notice on every other page ([f59bd1ec](https://github.com/informedica/GenPRES/commit/f59bd1eca31ab2f53e5c17461c3c0a74bc05d784))
* *(server)* Refuse debugging in production ([6df2e0df](https://github.com/informedica/GenPRES/commit/6df2e0dfe054e2469cc66986b369f9cea27d03be))

### 🐞 Bug Fixes

* *(client)* Never trace against production data ([0ca1ce86](https://github.com/informedica/GenPRES/commit/0ca1ce8654968bfea58cc52a2ed952aca3aadfcc))
* *(client)* Redact the admin password and token in the trace ([dcc7a187](https://github.com/informedica/GenPRES/commit/dcc7a1877071c20b138824c2f606b88b3580bc81))
* *(client)* Keep the admin token in the trace ([1c6f95b8](https://github.com/informedica/GenPRES/commit/1c6f95b83a3dccc39b9c18a5ab49f97d36ec5362))
* *(client)* Show the signing reset and the navigated context ([f55c6927](https://github.com/informedica/GenPRES/commit/f55c692719ea2c26f22d29b7c52e82b7b8a33190))
* *(client)* Describe the patient so two patients differ ([4dd1469f](https://github.com/informedica/GenPRES/commit/4dd1469f855d369d758415e8d19134e08d1dc56e))
* *(client)* Keep url free text out of the trail ([1ca344c4](https://github.com/informedica/GenPRES/commit/1ca344c4ad8ae41fef216c1398887c5230dec031))
* *(client)* No step call in the trail without a component ([162e0cb5](https://github.com/informedica/GenPRES/commit/162e0cb5d6aad6f2ee6f2c4506f612977b3f64f1))
* *(client)* Name the nutrition slot's state as its selection ([67cbf44e](https://github.com/informedica/GenPRES/commit/67cbf44e889004749be3bd9c7ac88c3b047af56f))
* *(client)* A cleared order field reads onChange none in the trail ([72ecff76](https://github.com/informedica/GenPRES/commit/72ecff7635fea53325cc360c68856ec0084d9b19))
* *(client)* The readiness rule warns per missing dimension ([c0e40547](https://github.com/informedica/GenPRES/commit/c0e405479c1a59266ac90f0bcbdb9c1f0610affd))
* *(genorder)* Offer a patient without a department the default's forms ([46a40f0a](https://github.com/informedica/GenPRES/commit/46a40f0a9f61ffdd58c9badf54f1faee33a71990))
* *(genorder)* Keep the patient's department when no departments loaded ([672fc43d](https://github.com/informedica/GenPRES/commit/672fc43dce9a3eab080896e5ad2a5017a797b466))
* *(server)* Bind admin tokens to the server mode ([533cc4d9](https://github.com/informedica/GenPRES/commit/533cc4d9de86dca7dfdf47c9cdf799e7afcddb1e))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/066475f9c349c1191387bb6179929d4c9a32fc10..e01baa5b1c46e67bc83197c4594f06064b11e75f)</small></strong>

## 0.1.2-alpha.40 - 2026-09-29

### 🐞 Bug Fixes

* *(server)* Parse log analyzer numbers invariantly ([709790c8](https://github.com/informedica/GenPRES/commit/709790c84fbf04212039dcecf2a55b5401d6fa15))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/cd23bd2fd0d0397ea9e3b71e192437ec7f7d8755..066475f9c349c1191387bb6179929d4c9a32fc10)</small></strong>

## 0.1.2-alpha.39 - 2026-09-29

### 🚀 Features

* *(api)* Add the plan frequency header and step terms ([9d3141d2](https://github.com/informedica/GenPRES/commit/9d3141d2b70aae2bfe8810ce64e48c686f6276db))
* *(client)* Add the rule for how long a server error stays ([cc99fc49](https://github.com/informedica/GenPRES/commit/cc99fc49ea4fb7dab74b070d69e4121c350282c7))
* *(client)* Decide the cross and arrow per field ([2dedcd6f](https://github.com/informedica/GenPRES/commit/2dedcd6f592d899db931264c3bf37164a918516a))
* *(client)* The arrow reopens an order field ([36bc1fa5](https://github.com/informedica/GenPRES/commit/36bc1fa56ecb1e2861ecec8c5f422102c8086df4))
* *(genorder)* Reopen a cleared pick by a reset ([561e8f89](https://github.com/informedica/GenPRES/commit/561e8f89173eb68cf7ee6a1ab9575e50b9230128))
* *(genorder)* List a chosen filter field's alternatives ([3c944952](https://github.com/informedica/GenPRES/commit/3c944952113e0946c9c86ceb8a818e2eb29e9c5c))

### 🐞 Bug Fixes

* *(api)* Parse sheet floats in the browser as .NET does ([8ad134b5](https://github.com/informedica/GenPRES/commit/8ad134b525325ee3f7c3f516a271ad00b8c017f9))
* *(client)* Keep the plan's action row still on a selection ([1ae556b8](https://github.com/informedica/GenPRES/commit/1ae556b893ca1e69b68becc533a24e46f7ef172f))
* *(client)* Stretch the totals bar to the page width ([19cd9e6f](https://github.com/informedica/GenPRES/commit/19cd9e6f459d3d84567cbe2fba24cd1206582c99))
* *(client)* Localize the plan header and step titles ([043511dc](https://github.com/informedica/GenPRES/commit/043511dcecaa0c6e972888d1e26d8055d66d1c3e))
* *(client)* Clear the server error when its request succeeds ([a7861956](https://github.com/informedica/GenPRES/commit/a7861956ee949113a1f1ff67cc77a4bb12906b7d))
* *(client)* Let no stale success clear a newer error ([8edeefc5](https://github.com/informedica/GenPRES/commit/8edeefc57c937249d11a7ae1516b3cf37d0caae2))
* *(client)* Keep no state on a busy reopen ([a720469a](https://github.com/informedica/GenPRES/commit/a720469a9903a6e4691c3c3a9438308b0de7e2bf))
* *(client)* No reopen while a request is under way ([dd88f489](https://github.com/informedica/GenPRES/commit/dd88f4893ab01809d82bd4228f3e8b5695e55d70))
* *(genorder)* Pick only a step that moves its variable ([2c0b0225](https://github.com/informedica/GenPRES/commit/2c0b022573799bc2d5bb9be7d3377f2e49a4cfb1))
* *(genorder)* Never swap a filter choice for another ([f4c10a47](https://github.com/informedica/GenPRES/commit/f4c10a477c92db49dac4b986599c34ab3b0e9e4a))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/9fc7be8ab5fd31cb1e37df5451ee78f5f99d2b57..cd23bd2fd0d0397ea9e3b71e192437ec7f7d8755)</small></strong>

## 0.1.2-alpha.38 - 2026-09-29

### 🚀 Features

* *(client)* Draft the plan context and difference rules ([f77a590d](https://github.com/informedica/GenPRES/commit/f77a590db40f9c23027b84f25de415546ffcb8be))
* *(client)* Add the plan context and difference rules ([fedd888e](https://github.com/informedica/GenPRES/commit/fedd888ef379076b83ef3352925afe842c8552d4))
* *(client)* List only what differs in the sign dialog ([f302834e](https://github.com/informedica/GenPRES/commit/f302834ed269f2239a5bb2f71251d0af2d253090))
* *(client)* Keep plan orders to the plan context rule ([720e74d1](https://github.com/informedica/GenPRES/commit/720e74d19743200411bbcf498c6c1226a5d9d529))
* *(client)* Add the plan cell rule ([98844044](https://github.com/informedica/GenPRES/commit/98844044c8c8b8293549f1ba41222d9be7da0da2))
* *(client)* Step plan orders from the table ([bf2c3d37](https://github.com/informedica/GenPRES/commit/bf2c3d373672bbe15c32b94a5a8577ffd9fd00ab))

### 🐞 Bug Fixes

* *(client)* Count another order and unit as changed ([40b4b526](https://github.com/informedica/GenPRES/commit/40b4b5262fe2c7e6890bece0546a4edd5d8d565d))
* *(client)* Freeze the sign dialog's differences at sign ([52fca39a](https://github.com/informedica/GenPRES/commit/52fca39a79f9344ee7ae2af08f28a08bfa044177))
* *(client)* Show a fixed field's values as a range ([36669d2d](https://github.com/informedica/GenPRES/commit/36669d2d9efdaccb38093e1e343bf54e3b667fd9))
* *(client)* Keep plan cell steps from being lost ([3bc1194f](https://github.com/informedica/GenPRES/commit/3bc1194f5ffe8b7f46829165a956a71db47b7d74))
* *(client)* Count only step button clicks in a plan cell ([2ec6f831](https://github.com/informedica/GenPRES/commit/2ec6f831326c4cc6dbb05f4f1fc1047ceed909f9))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/696be8c8ad2c1cdc07dae951f6d657921235b5e6..9fc7be8ab5fd31cb1e37df5451ee78f5f99d2b57)</small></strong>

## 0.1.2-alpha.37 - 2026-09-28

### 🚀 Features

* *(api)* Draft the refusal on the contract and its terms ([b8f4ee7d](https://github.com/informedica/GenPRES/commit/b8f4ee7d6b8316e832ae9acb11843bcca27d1185))
* *(api)* The refusal on the contract and its terms ([c2f42172](https://github.com/informedica/GenPRES/commit/c2f421727e5a97a37f95163b11129fade2ed6164))
* *(client)* The patient in the middle of the title bar ([d3734b6c](https://github.com/informedica/GenPRES/commit/d3734b6c5d85fa51f7548c19c444e3ad2487c529))
* *(client)* The patient as id, name and birthdate on one line ([24e541fe](https://github.com/informedica/GenPRES/commit/24e541fec7dd9ec24913087494f6df3333e24833))
* *(client)* Draft the fold rule of a section of fields ([78c572c5](https://github.com/informedica/GenPRES/commit/78c572c58aee88993804ddc9ccd4f1d871444155))
* *(client)* The fold rule of a section of fields ([fd56845f](https://github.com/informedica/GenPRES/commit/fd56845ffc1838b128b5604a2da24a2eb91f28bb))
* *(client)* Fold the preparation section once solved ([c7429553](https://github.com/informedica/GenPRES/commit/c7429553524c9804ca56c8eba9ffd67101e627f6))
* *(client)* Fold the preparation section behind its heading ([6de134ac](https://github.com/informedica/GenPRES/commit/6de134ac478ed967c7d600c19eb180b4cfca1edf))
* *(client)* The expand icons the fold button uses ([f42a03df](https://github.com/informedica/GenPRES/commit/f42a03df615e77a7b46e3b52222403b291a18f2a))
* *(client)* Draft the refused answer in the machine and on the server ([ecd5c9a1](https://github.com/informedica/GenPRES/commit/ecd5c9a1ec40303281629f9b3b4395a68663f0c7))
* *(client)* The refused answer reaches the page in place ([030b7dff](https://github.com/informedica/GenPRES/commit/030b7dff41d776cedb2e716d70850c0dd39ba6f8))
* *(client)* Draft the words of a refusal ([dbf83b56](https://github.com/informedica/GenPRES/commit/dbf83b56f793ace115ab5035006e330e112f605f))
* *(client)* The page says why no dose can be shown ([1cdb79b1](https://github.com/informedica/GenPRES/commit/1cdb79b1a908bd8d53a2feb486a80db41580f91a))
* *(client)* Draft the argumentation policy and its messages ([c09ac494](https://github.com/informedica/GenPRES/commit/c09ac494948a09cda4f1a9e07219a37e579586db))
* *(client)* The argumentation policy and its two messages ([a66e305a](https://github.com/informedica/GenPRES/commit/a66e305a530e6558eaac336fad18e80109e76259))
* *(client)* The argumentation field in the dialogs ([61a1a260](https://github.com/informedica/GenPRES/commit/61a1a260ec930c662f880182c9332ad444027a09))
* *(genorder)* Typed refusal when no dose rule allows the pick ([7a7893cd](https://github.com/informedica/GenPRES/commit/7a7893cd5196784f906dae7d3a731051909711ed))
* *(genorder)* Evaluate answers a typed refusal, no dose rule found ([2945e8e7](https://github.com/informedica/GenPRES/commit/2945e8e77c796e85bf7e9d13d13e6d1d02631d7d))
* *(genorder)* A third refusal for rules without products ([ecef8299](https://github.com/informedica/GenPRES/commit/ecef82999664fb521b069bb84278028dea320d30))
* *(genorder)* The plan context evaluated as an outcome ([b8d27184](https://github.com/informedica/GenPRES/commit/b8d27184518a1d563768f42ab58a84553dd4804a))
* *(genorder)* Draft the argumentation, domain to store ([1f906140](https://github.com/informedica/GenPRES/commit/1f906140b68494743b21cfc579633e3f6260578b))
* *(genorder)* The argumentation, domain to store ([ee950815](https://github.com/informedica/GenPRES/commit/ee950815411612b41ec0248dc6de44b3ffadba2f))

### 🐞 Bug Fixes

* *(api)* Draft the invariant parse of sheet floats ([099eecbf](https://github.com/informedica/GenPRES/commit/099eecbf0ebdf433a694796a60c78fcecf2f7ada))
* *(api)* Parse the sheet floats with the invariant culture ([23da4a1b](https://github.com/informedica/GenPRES/commit/23da4a1bfa90b7a109adf7079b519949bffe1f1d))
* *(client)* Show a frequency range in its field ([bf374828](https://github.com/informedica/GenPRES/commit/bf37482813e3ae08f76a467b0b884978e05ece75))
* *(client)* Keep a preparation range, name the fold button ([16c17dd6](https://github.com/informedica/GenPRES/commit/16c17dd6855cea813bf9a2879b988b0e53ffd623))
* *(client)* Identified patient data is never cleared ([d84ddd94](https://github.com/informedica/GenPRES/commit/d84ddd943fb8b5256fe0e3ace8c79bcd53f8aed9))
* *(client)* Valid markup in the sign dialog ([1ff33a03](https://github.com/informedica/GenPRES/commit/1ff33a03fb3d22833985de6636b7ac226964b777))
* *(client)* The refusal notice defers to the missing weight or height ([33fa278a](https://github.com/informedica/GenPRES/commit/33fa278aebfdad0375e0c734dc1785b841dce11d))
* *(client)* The text shows while a recalculation runs, and is capped ([41bfc9f9](https://github.com/informedica/GenPRES/commit/41bfc9f9f4943165a43b4d2c045fcb9125ab8a93))
* *(client)* The argumentation draft goes with the dialog on Escape ([c181b3c9](https://github.com/informedica/GenPRES/commit/c181b3c945f6a1a24ae1166472b11206a1afd90a))
* *(client)* Draft the reset clearing the argumentation ([49ba3de0](https://github.com/informedica/GenPRES/commit/49ba3de045ad0e73d9061585ecadb52b5ca1afb1))
* *(client)* A reset of the order clears the argumentation ([f630d0b2](https://github.com/informedica/GenPRES/commit/f630d0b21028b5ec2a66df1997f7382b6c694986))
* *(client)* The reset takes the text with it as it goes out ([24ed597a](https://github.com/informedica/GenPRES/commit/24ed597aa95233d66a152964cd2eaf9b89f02e73))
* *(client)* The patient panel shows the App's draft ([d0e18cde](https://github.com/informedica/GenPRES/commit/d0e18cde3737fa76fbccea10723e66205b1ca06f))
* *(client)* A cleared weight or height stays cleared ([5c2cd0e3](https://github.com/informedica/GenPRES/commit/5c2cd0e3f6c1bb3ba6b9a4528454fa2b28c884aa))
* *(genorder)* A reload refreshes the rules before the pick is checked ([847d5ad6](https://github.com/informedica/GenPRES/commit/847d5ad6d5aece14d4c8a28ced898d0f8a7449cb))
* *(genorder)* The intake after a reload reads the totals reloaded ([af643b99](https://github.com/informedica/GenPRES/commit/af643b99a7556be40ab8e4d32e9f3b3c4e2338e6))
* *(genorder)* A context made afresh keeps its argumentation ([2b5884d5](https://github.com/informedica/GenPRES/commit/2b5884d58536128f5c4b7dc19b7324224761cc47))
* *(server)* Draft filling in missing estimates ([5861f1e2](https://github.com/informedica/GenPRES/commit/5861f1e29bd995950e2081b0a86fc0173e07a611))
* *(server)* Fill in the estimates a patient lacks ([8a4fc937](https://github.com/informedica/GenPRES/commit/8a4fc93727c9b146b1a0cfc7743f8440304a25af))
* *(server)* Sign the plan without estimates ([3d762264](https://github.com/informedica/GenPRES/commit/3d762264dcf1bb2d94c1fc7f0ea1d4ddbc150a6b))
* *(utils)* Strip surrounding quotes in loadDotEnv ([9774a460](https://github.com/informedica/GenPRES/commit/9774a4602d5d07b15838ef5628fdc4cb743e8d6c))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1f7a7c5325618a00b87221b3f754082a4d70494b..696be8c8ad2c1cdc07dae951f6d657921235b5e6)</small></strong>

## 0.1.2-alpha.36 - 2026-09-27

### 🚀 Features

* *(client)* The quantity field in five slots ([2d102ff8](https://github.com/informedica/GenPRES/commit/2d102ff8922e5a70e3d75789788733c52357d52f))
* *(client)* The quantity field as a segmented group ([1e9ac406](https://github.com/informedica/GenPRES/commit/1e9ac40652d948a70b080ab14ba03f4c9ee48c48))
* *(client)* Pick the median with a click on a range ([892f2327](https://github.com/informedica/GenPRES/commit/892f2327e1ad88146c1cbcf6d49187357646e02e))
* *(client)* Ask to pick a value in an empty field ([7e545773](https://github.com/informedica/GenPRES/commit/7e5457732763205e793e36f31e01cfa4abaa367b))

### 🐞 Bug Fixes

* *(client)* Keep the order fields still while loading ([46960aa9](https://github.com/informedica/GenPRES/commit/46960aa90074e6af9c7e5636ea428e5bed808530))
* *(client)* Keep a narrow quantity field readable ([2a88f516](https://github.com/informedica/GenPRES/commit/2a88f5167f207252e3210016ae5e11094cd823c1))
* *(client)* Keep the nutrition fields still while loading ([8cc4e8ed](https://github.com/informedica/GenPRES/commit/8cc4e8eda3451b36d63d95f8434747e717cd8a42))
* *(client)* Make the median reachable and translatable ([2a0b66e8](https://github.com/informedica/GenPRES/commit/2a0b66e857148dd6c4a1b1948db3fd9ee2eb6e50))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/b8b294113d29e8c9f71189a28f7bc1c4149a2d73..1f7a7c5325618a00b87221b3f754082a4d70494b)</small></strong>

## 0.1.2-alpha.35 - 2026-09-27

### 🚀 Features

* Refresh the patient data from the EHR ([3c096387](https://github.com/informedica/GenPRES/commit/3c0963874cfa74e218346db26776f5cd2b8f1e52))
* *(client)* Hold the patient context on new orders ([b3273bee](https://github.com/informedica/GenPRES/commit/b3273bee572d92e7db858bdee323e5288d552573))
* *(client)* Block the order plan while signing ([cddcab7e](https://github.com/informedica/GenPRES/commit/cddcab7e9f77c3d84042d53726b3c74145a316d2))
* *(client)* Hold the patient data on new orders ([068b28d8](https://github.com/informedica/GenPRES/commit/068b28d85d956ae97668a28b86627cac07ff6f82))
* *(client)* Keep held data on a notice accepted ([eebc55a7](https://github.com/informedica/GenPRES/commit/eebc55a776b94c2dccd1865e51e0b8a812ff402d))
* *(server)* End a Session left idle, as a script ([321f79f2](https://github.com/informedica/GenPRES/commit/321f79f2e036dd38f33047fdbe3beefa5ad3b781))
* *(server)* End a Session left idle ([a7905c4e](https://github.com/informedica/GenPRES/commit/a7905c4e9cb9d5ba0d6ac7e70cf69d8bba97596a))
* *(server)* Refuse a sign over mixed patient data ([0b89db78](https://github.com/informedica/GenPRES/commit/0b89db78a7ef0733129b13de2bb326047dc93328))

### 🐞 Bug Fixes

* *(client)* Hold keyboard edits, remove when settled ([829817af](https://github.com/informedica/GenPRES/commit/829817af1978164b98999019e13d4adde2a8f661))
* *(client)* Say which data a held notice signs ([d730ec6b](https://github.com/informedica/GenPRES/commit/d730ec6b0cbd04e968a4341087141cd35db11af7))
* *(client)* Tell a refresh that did not happen ([4ab8d62f](https://github.com/informedica/GenPRES/commit/4ab8d62f7bda2b309485d7d08d9dd2b37904a898))
* *(server)* Read the idle clock under the port's lock ([a4b04754](https://github.com/informedica/GenPRES/commit/a4b04754ad760d6ff3ca83d8e45ae6a4f6c58f85))
* *(server)* Answer a store failure at the age as StoreFailed ([ca4f9400](https://github.com/informedica/GenPRES/commit/ca4f940045539f7e5a17f9f81da5fd63b25ee471))
* *(server)* Compare the location at the challenge ([96ba7cff](https://github.com/informedica/GenPRES/commit/96ba7cff09496c6a4dc2543602f4b4620ec1ee70))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/60eecb42254166e97e589ef502bfd96539659712..b8b294113d29e8c9f71189a28f7bc1c4149a2d73)</small></strong>

## 0.1.2-alpha.34 - 2026-09-26

### 🚀 Features

* *(api)* Prove what a patient setter keeps, as a script ([e188da2b](https://github.com/informedica/GenPRES/commit/e188da2bfb7fbac03b6303204a36872ae6d89f09))
* *(client)* The patient after the sign, as a script ([85cbf589](https://github.com/informedica/GenPRES/commit/85cbf5892579d112ff8aa65ab53105e669913789))
* *(client)* The identified patient in the title bar and the panel ([e06b9a97](https://github.com/informedica/GenPRES/commit/e06b9a976454acfb015771aef43af81fe572af1a))
* *(client)* The patient id in the panel, the name in the title bar ([de40e9de](https://github.com/informedica/GenPRES/commit/de40e9deb14155e752c99f906c3f5bcc120b291a))
* *(gencore)* The patient with the identity on it ([7af02f91](https://github.com/informedica/GenPRES/commit/7af02f91798b21d3cbc0227a83bda1e77289c860))
* *(genform)* Prove what no department means, as a script ([698c5bf3](https://github.com/informedica/GenPRES/commit/698c5bf3983667cd2cacd8dd02877afa277a1497))
* *(genform)* The department default from one source, as a script ([092ca259](https://github.com/informedica/GenPRES/commit/092ca259d43b6d152bc48e7aa79a20fd04989703))
* *(genform)* Prove that an adult rule matches adults only, as a script ([fe079be0](https://github.com/informedica/GenPRES/commit/fe079be014a14dd5b9931f1dd86f6260b05d90ec))
* *(genform)* An adult rule matches adults only ([248f19b3](https://github.com/informedica/GenPRES/commit/248f19b3174165e528ae03ba5fb2fda374dbcebd))
* *(genform)* The EHR's patient data and its projection ([b262d5a4](https://github.com/informedica/GenPRES/commit/b262d5a41e3c91832129e34573eb42342683ff99))
* *(mcp)* Prove the department input checked, as a script ([80a8cd3d](https://github.com/informedica/GenPRES/commit/80a8cd3df301913cc1fdbf38aba4db55f3560462))
* *(mcp)* Check the department input against the rules' names ([5cf316fe](https://github.com/informedica/GenPRES/commit/5cf316fe6f9a0e872b25fccad6dfa31bebcdf423))
* *(server)* Prove the estimate on the server, as a script ([ed1b57d4](https://github.com/informedica/GenPRES/commit/ed1b57d428244952210b2a16a6ae1a35cd0defd7))
* *(server)* Estimate weight and height on the server ([a02912d1](https://github.com/informedica/GenPRES/commit/a02912d13b086844fc47488a286c7fc7d4ff585d))
* *(server)* The EHR's patient data as the core patient ([ea426c54](https://github.com/informedica/GenPRES/commit/ea426c54504866e6d087db0703582f9ecf3f0904))
* *(server)* The core birthdate fully specified ([2184d71f](https://github.com/informedica/GenPRES/commit/2184d71f8e285ab075acfcbc907271fc173f1cc8))
* *(server)* The Session opens on the EHR's patient data ([3352531b](https://github.com/informedica/GenPRES/commit/3352531b6bbfb6770a58612a3d8ddb738b03444c))
* *(server)* The store keeps the EHR data a Session opened on ([5a6858de](https://github.com/informedica/GenPRES/commit/5a6858ded2419ce8a487e6697cc0fe6974b7ac16))
* *(server)* What the challenge compares, as read ([b91c09d4](https://github.com/informedica/GenPRES/commit/b91c09d4e5e665bbd94bb4900af27fe7f2ba6a28))
* *(server)* The challenge compares the EHR data as read ([18f0aa5d](https://github.com/informedica/GenPRES/commit/18f0aa5d41de2f1f0c6b3f05262d9e060d00e90c))
* *(server)* The age on each request, as a script ([ffcd67fb](https://github.com/informedica/GenPRES/commit/ffcd67fb53821ca5f5b54d5409df10a8f1888480))
* *(server)* The age on each request ([fbdf2904](https://github.com/informedica/GenPRES/commit/fbdf290472a7cd46bbcbee95d08e245ec59217c8))
* *(server)* The measurement recorded, as a script ([0e7ec358](https://github.com/informedica/GenPRES/commit/0e7ec358c53e793ffd6b0c109f969fb9f8972fd7))
* *(server)* What the Session holds of the user's measurements ([7a656406](https://github.com/informedica/GenPRES/commit/7a656406997b6edb7d93e11b37d917aaed3cc946))
* *(server)* The measurement recorded on each request ([61b35386](https://github.com/informedica/GenPRES/commit/61b3538616917682c64d82148cc17d9d4e08359d))
* *(server)* The version's identity and the age after the sign, as a script ([ae0ea812](https://github.com/informedica/GenPRES/commit/ae0ea812e9f0b2a97fecee78bf983809554b8ffd))
* *(server)* The version names its patient ([dde8d4d5](https://github.com/informedica/GenPRES/commit/dde8d4d541f7aeecd0e1103e7d53d343e6ae846e))
* *(server)* The age after the sign ([8e967ec1](https://github.com/informedica/GenPRES/commit/8e967ec1f8fabf07f977c9f63155cb4acba0bed4))
* *(server)* The version's identity in the record's columns ([f017c5d8](https://github.com/informedica/GenPRES/commit/f017c5d868de5c786d7ad71061920e8fd6def856))
* *(ui)* Ask before the patient panel's reset, on a bounded button ([439f7dfc](https://github.com/informedica/GenPRES/commit/439f7dfcc37911e8daed4a5745829aa92b770ad9))
* *(ui)* Show the department in force in the patient panel ([f2f4a62c](https://github.com/informedica/GenPRES/commit/f2f4a62c094fe0cbc39e14a3eb32645cc4df3935))
* *(ui)* The department chosen in the patient panel ([66255b06](https://github.com/informedica/GenPRES/commit/66255b066dc631b30d1d941eb6d081850d9f0f1d))

### 🐞 Bug Fixes

* *(api)* Keep the measured weight and height on an age edit ([ac34ed4e](https://github.com/informedica/GenPRES/commit/ac34ed4e5f0b4dbe8d4046e07f7fc290022b3ae7))
* *(api)* Estimate by the age past the neonatal tables' reach ([3747b100](https://github.com/informedica/GenPRES/commit/3747b100958fd35207ccd3a3e2f0d62d2279e120))
* *(api)* Judge each neonatal table by its own reach ([bee44739](https://github.com/informedica/GenPRES/commit/bee44739b6b85397422dd747d8b18135b16a760a))
* *(api)* Answer no estimate for a sex the table has no row for ([bdef5775](https://github.com/informedica/GenPRES/commit/bdef5775634bd82345d01af70d9d5a68ae5cfe89))
* *(api)* Keep measured values on a gestational-age or measure edit ([44b98e59](https://github.com/informedica/GenPRES/commit/44b98e5961e7f0f53180ca11b064b0187cf656b2))
* *(client)* Whom the version names, the name as text, the block capped ([df7a9833](https://github.com/informedica/GenPRES/commit/df7a98333d7b695056ff3a33b36cd39d80ee5f55))
* *(client)* The patient's name in the title bar only ([eefbd5d0](https://github.com/informedica/GenPRES/commit/eefbd5d01959fab0c9440e31aef199ce70a4dab8))
* *(client)* Fit the order plan above the totals bar ([332a68fa](https://github.com/informedica/GenPRES/commit/332a68faf903ba52cc4d48e2b6e5319bf89a4b9e))
* *(gencore)* An identity needs the EHR's id ([ce4b54b9](https://github.com/informedica/GenPRES/commit/ce4b54b92d1054b842acebd4f03b473576e5addf))
* *(gencore)* A ward named after its kind keeps its name ([983c3d55](https://github.com/informedica/GenPRES/commit/983c3d55b4c76469b844a2ab46ca94d46a1be151))
* *(genform)* A patient with no department matches no ward rule ([418e98f7](https://github.com/informedica/GenPRES/commit/418e98f71a0f5c4ada024e6d3a06a5f960aa57ab))
* *(genform)* One department default, applied where rules match ([20b0d6cd](https://github.com/informedica/GenPRES/commit/20b0d6cd069185a7b39f3f4588926b6900487d77))
* *(genform)* The departments from the dose rules too, exact name first ([7f411eca](https://github.com/informedica/GenPRES/commit/7f411eca55a0f7333a5f5af0d16bb7ec029f6e90))
* *(genform)* The adult threshold in days, as a patient's age is written ([285fbccb](https://github.com/informedica/GenPRES/commit/285fbccbe61790ebbbca22fa4b89fcc6690b84ec))
* *(mcp)* Name the measure the estimate left blank, and why ([5fef67ab](https://github.com/informedica/GenPRES/commit/5fef67ab0cc33d17eb9ca4924218a54e5dff53c9))
* *(server)* Refuse, not answer nothing, when the estimate is blank ([e0ca4e08](https://github.com/informedica/GenPRES/commit/e0ca4e086d4b2a7085fcb6809ff4e2aa1ec7fe64))
* *(server)* The challenge projects at the date of the open ([5082af81](https://github.com/informedica/GenPRES/commit/5082af81fb938dbbf1ac15da4106ddd1d09f5aee))
* *(server)* A nameless ward and the EHR columns read as written ([927a15a4](https://github.com/informedica/GenPRES/commit/927a15a4bbc5cad1c6769e6fc66550487abb583c))
* *(server)* A notice from before the read columns is not held ([f3a33e1f](https://github.com/informedica/GenPRES/commit/f3a33e1f59ad8289bb2b0fc08ece6bc32b818ff4))
* *(server)* A gestational age row has its weeks and its days ([d70c2af9](https://github.com/informedica/GenPRES/commit/d70c2af9c9d8948b7a1ba18a9371654a4dea33b6))
* *(server)* The version names the patient of the read signed on ([b7e69c1a](https://github.com/informedica/GenPRES/commit/b7e69c1ae8683e785529b45614244f1edf9fc247))
* *(server)* A measurement change spends the standing challenge ([4b382ae9](https://github.com/informedica/GenPRES/commit/4b382ae9e3fc4062fbfdd97f49c26024cbf42938))
* *(server)* Hold the identity columns to the identity's rules ([040b58fe](https://github.com/informedica/GenPRES/commit/040b58febda3ea425f66039baffd08864e0de659))
* *(server)* Pass the measured weight as a decimal ([060de3f1](https://github.com/informedica/GenPRES/commit/060de3f1e40709f88214b9d2624ff16c2e1e5784))
* *(ui)* Name the launch, not the url, for a session's department ([1a5de91f](https://github.com/informedica/GenPRES/commit/1a5de91fa3d6f95871450c2cc162092878cafbf0))
* *(ui)* Import Box in the patient panel's access block ([38b81a37](https://github.com/informedica/GenPRES/commit/38b81a37cc3991008c03796919096fbe044bbbc1))
* *(ui)* Keep the department in force among the panel's options ([b2c4b970](https://github.com/informedica/GenPRES/commit/b2c4b970f5933ff443f954cce22a9640838790c5))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1a9664804acb0be1b69cea9ea7619bf5d1209ccd..60eecb42254166e97e589ef502bfd96539659712)</small></strong>

## 0.1.2-alpha.33 - 2026-09-25

### 🐞 Bug Fixes

* *(docker)* Copy the build script sources from build/ ([5643f60f](https://github.com/informedica/GenPRES/commit/5643f60f65d1a342ee1a1e8c2d170e9efb703ff9))

    The published Docker image is built again. It had been failing since
    the build script sources moved into build/, so releases were tagged
    without an image.

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/80ed9bdfc1b74f34b4db2c5742319e18dc1508cc..1a9664804acb0be1b69cea9ea7619bf5d1209ccd)</small></strong>

## 0.1.2-alpha.32 - 2026-09-25

### 🚀 Features

* *(api)* One severity type, script first ([eb64442b](https://github.com/informedica/GenPRES/commit/eb64442b6decedc971c1d64ee54bc365e7e705ef))
* *(api)* One severity type, migrated from the script ([ff132024](https://github.com/informedica/GenPRES/commit/ff132024cacd700d90644928894a350859e843d4))
* *(client)* State the theme palette and the colour tokens ([eec3111c](https://github.com/informedica/GenPRES/commit/eec3111c67dae11163a0e270398939e4e86b2e9e))
* *(client)* One severity renderer, and the formulary text on it ([bc6879c6](https://github.com/informedica/GenPRES/commit/bc6879c62e0463350b95f53d9e3c6237cf133325))
* *(client)* The order fields and the menu tints on the one renderer ([c7ad3e78](https://github.com/informedica/GenPRES/commit/c7ad3e786da699516cbf49bcd5063c161dcadaa4))
* *(client)* An action bar that places the buttons by what they do ([2ddf4832](https://github.com/informedica/GenPRES/commit/2ddf4832b01e85322a68944b66c94154c6b459bb))
* *(client)* A confirm dialog, and the order plan asks before removing ([86e7a177](https://github.com/informedica/GenPRES/commit/86e7a1773b23a04eec68d76c2f9a6d760edaf9b9))
* *(client)* A dialog shell, with the order plan and the page on it ([eb491b19](https://github.com/informedica/GenPRES/commit/eb491b19ed6257b6cf2ffc9175f62d9c9f2cd56e))
* *(client)* The stepper out of the select, the clear cross back in ([b9df2103](https://github.com/informedica/GenPRES/commit/b9df210368e4aabf60780aedafc1992ec3d13417))
* *(client)* A quantity field, with every order field on it ([22a1eb39](https://github.com/informedica/GenPRES/commit/22a1eb395813906f7240dedb588125974350ef83))
* *(client)* One rule for what a pick field offers, script first ([770e1f35](https://github.com/informedica/GenPRES/commit/770e1f35cf263e7e6f7d47b4dac014f4a23039d0))
* *(client)* The pick rule migrated into Client.Core ([74ea18b2](https://github.com/informedica/GenPRES/commit/74ea18b2095f5ddf1a38fdfcf7b02c153e82d304))
* *(client)* Pick fields on the one rule, with checkbox rows for many ([12449720](https://github.com/informedica/GenPRES/commit/124497201b5881cc62b9a18bd2f10f67e91c8a7c))
* *(client)* Why a value is marked, script first ([705f3cf9](https://github.com/informedica/GenPRES/commit/705f3cf906900bcf83f284ff9bfd747f86ca3752))
* *(client)* The severity reading migrated into Client.Core ([78f39fe9](https://github.com/informedica/GenPRES/commit/78f39fe96ea7b2d336ef6eb311a409ea1b82482a))
* *(client)* A severity mark with the reason on hover ([d3212a35](https://github.com/informedica/GenPRES/commit/d3212a3593f9d29f3ee6c3a263c91f951f0c9622))
* *(client)* A notice, with the seven hand-built alerts on it ([9772f3a7](https://github.com/informedica/GenPRES/commit/9772f3a7a27da3fc5dd8ef86b0b6462358854ac2))
* *(client)* A section heading, with the seven dividers on it ([644c0a74](https://github.com/informedica/GenPRES/commit/644c0a747396ec1265eacae94c28f85f42fac47d))
* *(client)* A value chip, with the nutrition summaries on it ([86c8ef54](https://github.com/informedica/GenPRES/commit/86c8ef540588054591cceeb7a458acb99d26ab73))
* *(client)* A disclosure that closes when the user says so ([a9c586f3](https://github.com/informedica/GenPRES/commit/a9c586f3ce84bc89667fb3f2821f62e716cdb1af))
* *(client)* A search field, with the two lists on it ([8f494175](https://github.com/informedica/GenPRES/commit/8f49417587c0718b6052450193fbd72d01b89614))
* *(client)* One row of list controls, one filter ([4bc70b57](https://github.com/informedica/GenPRES/commit/4bc70b579243584acba82161036aa2563f75f422))
* *(client)* A list as it goes on paper ([24eabef2](https://github.com/informedica/GenPRES/commit/24eabef2eac9d55f5c44e995f89985adfd1c46a4))
* *(client)* One word, and a bounded button, for a reset ([e99d71b4](https://github.com/informedica/GenPRES/commit/e99d71b40498e2ddba1f2968e2047c00d65b8cbd))

### 🐞 Bug Fixes

* *(api)* Let a prescribing field be changed without clearing it first ([3af2c2d6](https://github.com/informedica/GenPRES/commit/3af2c2d61c608d04ce0fafd6a23144a50e13e833))
* *(api)* Let a field be changed in the order its page offers it ([db8b3ac3](https://github.com/informedica/GenPRES/commit/db8b3ac343f1a7103d99c1af2bbdc825a8cda41f))
* *(api)* Leave a field the options it was picked from ([8db06a1f](https://github.com/informedica/GenPRES/commit/8db06a1f86807f9f195b6c55df095c1deb5cc470))
* *(api)* A medication and its indication do not clear each other ([22e302b8](https://github.com/informedica/GenPRES/commit/22e302b8281d7340a751a63c539ff65fb521410b))
* *(client)* Render italic text as italic, and drop a prop nothing keeps ([0d1882b8](https://github.com/informedica/GenPRES/commit/0d1882b8e407b78a62a29a4cb58457e3516dd8ac))
* *(client)* State MUI's light and dark shades beside each main ([8fd52b64](https://github.com/informedica/GenPRES/commit/8fd52b6465c1b591fb22721092121967dd1d168d))
* *(client)* Resolve the underline colour on the theme ([4d1c0775](https://github.com/informedica/GenPRES/commit/4d1c077540b530a8d062a5058b5a5d7ba9a05fa0))
* *(client)* Give the action bar the full width ([dae7fd32](https://github.com/informedica/GenPRES/commit/dae7fd3201ccfa7a839679beefb8429f3d82ace1))
* *(client)* Step buttons on the input's baseline, and a row that wraps ([5d7face2](https://github.com/informedica/GenPRES/commit/5d7face297c5a9d6f0299ce09480c8cf84201cd7))
* *(client)* A single value that can be stepped is not drawn as fixed ([32610479](https://github.com/informedica/GenPRES/commit/32610479edcf17be1ded9d2f784e89c37759d65b))
* *(client)* The field keeps its width with the stepper on the line ([e8d4a390](https://github.com/informedica/GenPRES/commit/e8d4a390c49ac565f6cba8e63aa27543fe9c3ce7))
* *(client)* The field spans the width it is given ([c746e0f8](https://github.com/informedica/GenPRES/commit/c746e0f8afa676f374eef421b403f76511664a2c))
* *(client)* Apply the one option also when the field becomes enabled ([99688c99](https://github.com/informedica/GenPRES/commit/99688c993d2bf53911a9cb3a33a9308bef35162b))
* *(client)* The reason says the bound as it is, and can be reached ([b79c82d6](https://github.com/informedica/GenPRES/commit/b79c82d6c40ec4606162ed595bdb7e26f75efd10))
* *(client)* Keep the notice's margin on the prescribing page ([9df892b9](https://github.com/informedica/GenPRES/commit/9df892b93b6e77af5c88e32aec74d598eee7bb04))
* *(client)* The mark's reason at the body text size ([c48cc4d0](https://github.com/informedica/GenPRES/commit/c48cc4d097a023c67269654f576671dc32980454))
* *(client)* Chips for values only, an icon on a raised one, and room ([b8a540cf](https://github.com/informedica/GenPRES/commit/b8a540cf76b8008aa717620354906c9e97e52615))
* *(client)* Each value its own severity, and a plus between items ([608135b6](https://github.com/informedica/GenPRES/commit/608135b6e03eb36cf99a44b58283603a3905359a))
* *(client)* An edit keeps the patient panel open ([30bdc1f1](https://github.com/informedica/GenPRES/commit/30bdc1f1c00c06951726766a7ae68f2351090559))
* *(client)* The search on the cards too, over the cells shown ([0006c437](https://github.com/informedica/GenPRES/commit/0006c437ed80eb633548c92bb75a3ebba6944ff3))
* *(client)* The card controls as a React element ([ddc71814](https://github.com/informedica/GenPRES/commit/ddc71814982a115ca755c8f3704b0bcf7f83ffea))
* *(client)* The list controls drawn on the grid ([88846dd6](https://github.com/informedica/GenPRES/commit/88846dd6b9d37685df5061a5cc121b9a74956cc8))
* *(client)* No filter in the grid's column menus either ([dcd76414](https://github.com/informedica/GenPRES/commit/dcd76414b9b120709b5a9df64ac8836ed1f15841))
* *(client)* The spinner off the reset button ([b0eb0e25](https://github.com/informedica/GenPRES/commit/b0eb0e2549333dfbe6e923e5876f35593bf86bba))
* *(client)* One rule for the cross on a dose field ([64518d31](https://github.com/informedica/GenPRES/commit/64518d31a568798950c484837630b4c575b6da51))
* *(client)* No cross where there is nothing to clear ([5ef4e989](https://github.com/informedica/GenPRES/commit/5ef4e9892282de397caf8f368c8b37a2b8826b65))
* *(client)* The pick rule reaches the fields that are typed into ([ef16ca39](https://github.com/informedica/GenPRES/commit/ef16ca390663aea55137a07e5ef07285d0d9cd1e))
* *(client)* The cross follows the rule in both shapes ([96653fc6](https://github.com/informedica/GenPRES/commit/96653fc697974bf3c2ec468d08aa3eea86ecda25))
* *(client)* A filter built out can be taken apart again ([c97b056e](https://github.com/informedica/GenPRES/commit/c97b056e4b87df3f2fdc3d74d9b4f771186765b4))
* *(client)* A shut field takes the clearing its cross asks for ([246102f4](https://github.com/informedica/GenPRES/commit/246102f449efa55036c208b94e81e55ca24edd81))
* *(client)* The cross back inside the field it empties ([e9d61807](https://github.com/informedica/GenPRES/commit/e9d61807096d84352f781e7b3fe76f2f674f9479))
* *(client)* A field offered as usable takes what it offers ([f87602f8](https://github.com/informedica/GenPRES/commit/f87602f8b6fa3a1c05b4249fe52ac87a4054f89b))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/58647c49c943f26178e02ce67c252538ede209a7..80ed9bdfc1b74f34b4db2c5742319e18dc1508cc)</small></strong>

## 0.1.2-alpha.31 - 2026-09-22

### 🐞 Bug Fixes

* *(client)* Keep what a page shows while a fetch runs again ([b4eb881d](https://github.com/informedica/GenPRES/commit/b4eb881d6bccd8883e8ac3e8b9e4b07ff7a2541d))

    The formulary, parenteralia, interactions and settings pages no longer
    blank while their data is fetched again: what they showed stays, greyed,
    with the progress over it, until the answer arrives.
* *(client)* The empty log list stays while the files are listed again ([00e900cb](https://github.com/informedica/GenPRES/commit/00e900cbeef3e5fc88abb84253013c2e16aec67f))
* *(client)* Mangle IOrderContext and IOrderPlan ([34615de5](https://github.com/informedica/GenPRES/commit/34615de58f99c63ee7d95a2c2bb2b9151317fdf6))
* *(mcp)* Require weight and height together for order context tools ([f174d94f](https://github.com/informedica/GenPRES/commit/f174d94fe3e223bf3bbf21913c0ea954489dd55e))
* *(mcp)* Address Greptile review ([40c73b97](https://github.com/informedica/GenPRES/commit/40c73b9797e8fbeb887f3524d8dd94a7b84c307b))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/50baef028ad1bb29ad6c0be209ce9e005395db2a..58647c49c943f26178e02ce67c252538ede209a7)</small></strong>

## 0.1.2-alpha.30 - 2026-09-22

### 🐞 Bug Fixes

* *(client)* Ask before leaving with unsigned work ([6ae44155](https://github.com/informedica/GenPRES/commit/6ae44155b838f3a976e49780db5d6c82f63b2d53))
* *(client)* Plan work told by its commands, guard policy under test ([68fffbba](https://github.com/informedica/GenPRES/commit/68fffbba5e555d574c7cd56c4ea0c20fc0582e1b))
* *(client)* A change while the signature is fetched stays unsigned ([3c211293](https://github.com/informedica/GenPRES/commit/3c2112932f1657f6719f162ebaacbc831301a8d6))
* *(client)* A Sign while one is under way keeps the work asked over ([e4a96626](https://github.com/informedica/GenPRES/commit/e4a96626f64c6df085445347de8c51ad03ea47ab))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/d52a0f9e83349458039aded148ba87d491d63a84..50baef028ad1bb29ad6c0be209ce9e005395db2a)</small></strong>

## 0.1.2-alpha.29 - 2026-09-22

### 🚀 Features

* *(client)* The first evaluation shown over the empty workbench ([13a9e0f4](https://github.com/informedica/GenPRES/commit/13a9e0f42dd8f241e3bc6eb096b7fb55ad570e43))
* *(client)* A cart open shown over the empty plan ([a4fd8d03](https://github.com/informedica/GenPRES/commit/a4fd8d033a5aa0f0223e629959329fee8e946d78))

### 🐞 Bug Fixes

* *(client)* A step during a request waits and goes out on the answer ([6d052d65](https://github.com/informedica/GenPRES/commit/6d052d6528529bdce579bb70e7d3a69ce34a3d3b))
* *(client)* The plan holds an order by the order's id, not the context's ([1702a0e8](https://github.com/informedica/GenPRES/commit/1702a0e8d9297cb5b19cf9253c5cd2b465919567))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/6df64ab687f61cbb2d8284729a80ef8dbfde3e79..d52a0f9e83349458039aded148ba87d491d63a84)</small></strong>

## 0.1.2-alpha.28 - 2026-09-21

### 🚀 Features

* *(logging)* Back Server and MCP logging with Serilog, relocate AgentLogging (#416) ([959db48d](https://github.com/informedica/GenPRES/commit/959db48d56403541aaf3f18d5ddd25a58601ae1d))

    Log output moves from the AgentLogging ring-buffer/flush-timer machinery to Serilog, giving structured log events
    and a stderr-only sink for the MCP host so tool-call logs never corrupt the JSON-RPC stdio stream.

### 🐞 Bug Fixes

* Ensure logger is threaded in ([ea7958cb](https://github.com/informedica/GenPRES/commit/ea7958cbcf91138f0d5d991bb08ae3ba177566ae))
* *(docker)* Keep the proprietary cache out of the image ([9785a8cd](https://github.com/informedica/GenPRES/commit/9785a8cddf2cf608bc16f1562a8c537409564206))
* *(docker)* Keep build output out of the build context ([de524992](https://github.com/informedica/GenPRES/commit/de52499257295b3d41b8ba0d630f8a7ba127ca1d))
* *(geninteract)* Fail an interaction query with no data behind it ([cf6d40e3](https://github.com/informedica/GenPRES/commit/cf6d40e3a798b193efb3ddd6821bc84dc6189166))
* *(logging)* Stop the Serilog async sink from silently dropping events ([76059ce1](https://github.com/informedica/GenPRES/commit/76059ce1bef4f3cc13dec898ef7a3caecee9c3d9))
* *(mcp)* Keep MCP stdout clean of non-protocol bytes (#416) ([1752c3b5](https://github.com/informedica/GenPRES/commit/1752c3b570c334ea3c2136eb8518ea59661019f9))
* *(mcp)* Write log events as JSON lines ([c704d61c](https://github.com/informedica/GenPRES/commit/c704d61cc96eac255fc6fb00aa3feadbb42976e6))
* *(server)* Stop the Web SDK publishing stray files ([88cbbe32](https://github.com/informedica/GenPRES/commit/88cbbe322d37775777f2fa0ffff39f397bc9683d))
* *(server)* Write log events as JSON lines ([25fa1e83](https://github.com/informedica/GenPRES/commit/25fa1e83081034b0f31202b7e82dabf321e6819b))
* *(server)* Read JSON log lines in the log analysis ([869f23ae](https://github.com/informedica/GenPRES/commit/869f23aee2046577a368ae45e5fc2ac89fd89565))

### ⚡ Performance Improvements

* *(logging)* Make solver and order debug logging lazy (#416) ([2258fc5b](https://github.com/informedica/GenPRES/commit/2258fc5b15a5b940e079b92c9dc862415750c216))
* *(mcp)* Render a log event once for both sinks ([9f209a58](https://github.com/informedica/GenPRES/commit/9f209a588944547c11d018197718f7ee3f07e51b))
* *(server)* Render a log event once for both sinks ([fa851dc5](https://github.com/informedica/GenPRES/commit/fa851dc59b95b5f59ee55060f1f852ae66822f63))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/24ce3c67b7983f74341ce0a4f296025cee0f6f80..6df64ab687f61cbb2d8284729a80ef8dbfde3e79)</small></strong>

## 0.1.2-alpha.27 - 2026-09-20

### 🚀 Features

* *(genorder)* An Order built from a Medication, as a pipeline ([c45760e6](https://github.com/informedica/GenPRES/commit/c45760e631e1970dc0e696355b8ea91cc1b5ec5e))
* *(genorder)* Set the constraints of an order variable, field by field ([69b1da46](https://github.com/informedica/GenPRES/commit/69b1da468a69eddbd58d348b1d1428945e9c6f9d))
* *(genorder)* The shape of an Order, built from a Medication ([8876f55e](https://github.com/informedica/GenPRES/commit/8876f55e8bbf4299efb5ab2cea969c16e881486f))
* *(genorder)* The constraints an item of an Order carries ([9de2f9db](https://github.com/informedica/GenPRES/commit/9de2f9db202ad0c5ef6368cd720649512a6cd288))
* *(genorder)* The constraints a component of an Order carries ([57623aca](https://github.com/informedica/GenPRES/commit/57623aca72c7c65294d922be8f99348bc30615e2))
* *(genorder)* The constraints the orderable of an Order carries ([94c93070](https://github.com/informedica/GenPRES/commit/94c93070e1347819415acb4df87398887cbecad7))

### 🐞 Bug Fixes

* *(genorder)* A component keeps its id through the Dto ([cc05932c](https://github.com/informedica/GenPRES/commit/cc05932c14b29ae4ca4b63b5c057286ed0048d31))
* *(genorder)* Say which medication could not be ordered ([56d4aa3e](https://github.com/informedica/GenPRES/commit/56d4aa3e0581ebebeec802761dbd74f55d7fdf53))
* *(genorder)* Throw the reason a medication could not be ordered ([748a351b](https://github.com/informedica/GenPRES/commit/748a351bdff8b3bb91dd16fee5be7729eefbf918))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/f57dfab229f71b443604d89bf84e11b8629abaea..24ce3c67b7983f74341ce0a4f296025cee0f6f80)</small></strong>

## 0.1.2-alpha.26 - 2026-09-18

### 🚀 Features

* *(server)* Add the SQL migration runner ([889bc4c9](https://github.com/informedica/GenPRES/commit/889bc4c9a53ded2d6c023db29bf04ccb1eefddb6))

    The session store's SQLite migration runner: numbered SQL scripts
    embedded in the server, each applied once, in order, in a transaction
    with its schema_version row. Not wired into the server yet.
* *(server)* Add the order plan record on SQLite ([3700c5f4](https://github.com/informedica/GenPRES/commit/3700c5f411c3862522e758646f9e59bb808c2493))

    The order plan record on SQLite: a patient's signed order plan
    versions loaded newest first and a signature's version inserted, the
    plan as canonical JSON under a JSON structure version. A row the
    release cannot read is kept as an unreadable entry with its identity
    and reason; a second version with the same number is a conflict. Not
    wired into the server yet.
* *(server)* Run the session port over a record store ([c16558c1](https://github.com/informedica/GenPRES/commit/c16558c1e9a43392464dbe3b3f5ee088def3d4d7))

    The session port runs over a record store: in memory as before, or
    the order plan record on SQLite, loaded per request and written by a
    signature. A record that cannot be loaded is answered as a store
    failure when signing. Not wired into the server yet.
* *(server)* Keep the order plan record in SQLite when set ([7d11d3f9](https://github.com/informedica/GenPRES/commit/7d11d3f9e4076f11fcc5a092af1eae41f5039007))

    The signed order plan versions can survive a restart in test and
    development: set GENPRES_DB_CONNECTION to a SQLite connection string,
    for example Data Source=data/db/genpres.db. Sessions, launches and
    credentials still live in memory. Production refuses to start with the
    setting.
* *(server)* Run a request's writes as a list ([8f5b61b1](https://github.com/informedica/GenPRES/commit/8f5b61b12212300abbd36776821b114790eaae59))
* *(server)* Every member returns the writes of its request ([b8609e62](https://github.com/informedica/GenPRES/commit/b8609e62a999bd292a681c0760159c51ede1f9b2))
* *(server)* Split callback into redeem and open ([b010eef5](https://github.com/informedica/GenPRES/commit/b010eef5d69050f533b938774a61222713ff431e))
* *(server)* Load a Launch from the session store ([e9ee8431](https://github.com/informedica/GenPRES/commit/e9ee843101695e31c612243601652836ac65fdfe))

    The session store on SQLite can read a Launch back from its rows.
* *(server)* Load a Session from the session store ([119e83d6](https://github.com/informedica/GenPRES/commit/119e83d60887a52051e3dcd3379af6fea2c39605))

    The session store on SQLite can read a Session back from its rows.
* *(server)* Write a request's session rows in one transaction ([503340b3](https://github.com/informedica/GenPRES/commit/503340b34d119b025ab79193a60600f3d0e46f41))

    The session store on SQLite writes what a request did as one transaction.
* *(server)* Read the rows a request can touch into its state ([53d12600](https://github.com/informedica/GenPRES/commit/53d12600bbf54ea8ff33b9ab8fecc2975c8ab345))

    The session store on SQLite reads back the rows a request works on.
* *(server)* The port loads the rows a request can touch ([a3678df4](https://github.com/informedica/GenPRES/commit/a3678df4d74f2eb9e798e30675471b8952749e06))

    Sessions, launches and their endings survive a restart of the server on
    the SQLite store, and a second server sees them.
* *(server)* No mail leaves before the writes that earned it land ([ae130081](https://github.com/informedica/GenPRES/commit/ae130081ff8778e970bdf5ef06e6ddcc87a50973))

    A request whose writes the session store refuses no longer sends mail.
* *(server)* The machine returns its credential, code and enrolment writes ([6e26206a](https://github.com/informedica/GenPRES/commit/6e26206a096436097805faa66510a7b8884cc104))

    The session store keeps what a PIN, a confirmation code and an enrolment
    attempt did.
* *(server)* A credential, a code and an attempt are read from the store ([84bb370d](https://github.com/informedica/GenPRES/commit/84bb370d7c2bb0a0fb278a386578022e8b286f48))

    A PIN set by enrolment, and the wrong-PIN count that guards signing,
    survive a restart of the server.
* *(server)* The machine returns what a Session holds in flight ([44e00933](https://github.com/informedica/GenPRES/commit/44e00933ad295f7cc5c6b58ea0c25a6ab4189159))

    The session store keeps the signing challenge a Session holds and the
    answer a Submission was given.
* *(server)* A Session reads back the notice, the challenge and the answer it was given ([2ed459a8](https://github.com/informedica/GenPRES/commit/2ed459a8685674a0ee203238193052916b33f118))

    A signing challenge and the answer a Submission was given survive a
    restart of the server, and a second server reads them.
* *(server)* Audit what a request did, with the writes it did it by ([e1a95d23](https://github.com/informedica/GenPRES/commit/e1a95d2343050b85d228b500830986708aeb7253))

    Every act of a Session — a launch and what it came to, an open, a
    signature and its refusals, a PIN set, a code mailed or entered wrongly,
    and the end of a Session — is now written to the audit table of the
    SQLite session store, in the same transaction as the act itself. A
    request that fails leaves no audit entry behind.

### 🐞 Bug Fixes

* *(genorder)* Write every DateTime in the canonical form as UTC ([72176c29](https://github.com/informedica/GenPRES/commit/72176c296b81105504b0847e2a618a36b81eee3e))
* *(server)* Keep malformed order plan rows as unreadable ([3178d810](https://github.com/informedica/GenPRES/commit/3178d810bd1ec92d6041fa71a53d1c07ea69bbbd))
* *(server)* A stored Role word this release does not know is no Role ([c52cd321](https://github.com/informedica/GenPRES/commit/c52cd3218773acd316e6ae63066a7e78c39c0d5c))
* *(server)* An ended Session never loads back open ([22bb3383](https://github.com/informedica/GenPRES/commit/22bb33830a3e6eb960b4b0b22d8a54efb6f08c72))
* *(server)* A database that cannot be reached fails the writes, not the request ([7943365a](https://github.com/informedica/GenPRES/commit/7943365a4ed315d6ba4c19a0920502f830035c13))
* *(server)* What a load reads is what the state holds after it ([d17a8a8c](https://github.com/informedica/GenPRES/commit/d17a8a8ca15d879bcc4a40fa57118c19aade228b))
* *(server)* A request with no rows to read never opens the database ([4cadfd0d](https://github.com/informedica/GenPRES/commit/4cadfd0dc36ac71683e4431901cb8a22cfb4f7ee))
* *(server)* Every mail a request earned is sent, not only a sign's ([2589cbb8](https://github.com/informedica/GenPRES/commit/2589cbb82b37acee20f8c95a12cd330f598fa246))
* *(server)* A try and a spending name the code the request read ([9ea2ade5](https://github.com/informedica/GenPRES/commit/9ea2ade50a588a7ef77858af8037961da12ff748))
* *(server)* An attempt another server dropped is gone, and a seed that fails refuses the start ([3b00ea5b](https://github.com/informedica/GenPRES/commit/3b00ea5bd63d464710c69b9eaede8c271d963231))
* *(server)* A store that cannot be prepared refuses the start, it does not crash ([30be51b1](https://github.com/informedica/GenPRES/commit/30be51b17a2cc5a464056fc1885bb3eec5bdf15e))
* *(server)* The seed asks and writes in one statement ([77f1d57e](https://github.com/informedica/GenPRES/commit/77f1d57edb0cc577ca0f2d5e2f573b9fb9369bdb))
* *(server)* The newest row is the only candidate, for a challenge as for a code ([0fd53687](https://github.com/informedica/GenPRES/commit/0fd53687f1df479cb595cba9851b583b33216a69))
* *(server)* Audit the request, not the write alone ([59079962](https://github.com/informedica/GenPRES/commit/590799629945b261bdc2ccd3d65f2e4b7734fe87))

    The audit of the SQLite session store now records a challenge issued, a
    notice told and a version opened, records an open once rather than twice,
    times a launch by the request that made it, and names the Session and the
    person on every entry of a request that knows them.

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/2b354af1e3d5b43113c71b4b7ba76dfa47a111b9..f57dfab229f71b443604d89bf84e11b8629abaea)</small></strong>

## 0.1.2-alpha.25 - 2026-09-17

### 🚀 Features

* *(genform)* Prototype the measured flags on the patient ([2deb14c1](https://github.com/informedica/GenPRES/commit/2deb14c1d034c58cc94a0f14eb4cd9780603f1b8))
* *(genform)* Add the measured flags to the patient ([1dc59c8a](https://github.com/informedica/GenPRES/commit/1dc59c8a1558ae01d134032ff2a2322c5aa28762))
* *(genform)* Prototype Patient.validate and Patient.Dto ([ae47c39e](https://github.com/informedica/GenPRES/commit/ae47c39eb93b2fdffc73c5880d6e0b6e0ca822f8))
* *(genform)* Add Patient.validate and Patient.Dto ([69b0184a](https://github.com/informedica/GenPRES/commit/69b0184aca4580f8fb17797bf5054de3f91bc958))
* *(genform)* Prototype the enteral tube as an access device ([524bf1ac](https://github.com/informedica/GenPRES/commit/524bf1ac0b38e61b061845e11980ac68261100b1))
* *(genform)* An enteral tube as an access device ([b165615b](https://github.com/informedica/GenPRES/commit/b165615bab125d21dd51c864d11245598b82ca81))
* *(genorder)* Prototype the order plan domain types ([5e3ddb45](https://github.com/informedica/GenPRES/commit/5e3ddb450d1868183f76585d9456b5c2bade8400))
* *(genorder)* Add the order plan domain types ([1a81d621](https://github.com/informedica/GenPRES/commit/1a81d6215bc4b407359ecbc26b07fb5d01ff7919))
* *(genorder)* Prototype Filter.Dto, OrderScenario.Dto, canonical form ([5b6ad2ed](https://github.com/informedica/GenPRES/commit/5b6ad2edb9c21635ad901a84fe5be582068fa22a))
* *(genorder)* Add Filter.Dto, OrderScenario.Dto and the canonical form ([92ac6bae](https://github.com/informedica/GenPRES/commit/92ac6baeb1a4350a0d543761ed58ad0df559d05f))
* *(genorder)* Prototype the order plan Dtos ([29e66f80](https://github.com/informedica/GenPRES/commit/29e66f802025b96d69db063500ab4b02014ba137))
* *(genorder)* Add the order plan Dtos ([befc5bc1](https://github.com/informedica/GenPRES/commit/befc5bc12470c07bfc8e58029b9712de3a8dad6f))
* *(genorder)* Prototype the order plan rules ([323733e6](https://github.com/informedica/GenPRES/commit/323733e6abb1c7d1d72728acee1eb0fa1b6569fa))
* *(genorder)* Order plan rules on the domain types ([466e36d0](https://github.com/informedica/GenPRES/commit/466e36d08c54b95dd56e738f143a9ce0dcefea5f))
* *(genorder)* Prototype the evaluation around a plan context ([1454e706](https://github.com/informedica/GenPRES/commit/1454e706dbc763837d76aebc98c2905cbad397dc))
* *(genorder)* The evaluation around a plan context ([64859521](https://github.com/informedica/GenPRES/commit/648595219880059c7e046a7106bd5612c3e81cc4))
* *(genorder)* Prototype the rules for a patient without a department ([c8b3eac7](https://github.com/informedica/GenPRES/commit/c8b3eac7f96bbb1aed47595af352608e09608321))
* *(genorder)* The rules for a patient without a department ([a790ee07](https://github.com/informedica/GenPRES/commit/a790ee07663cb720bdda2354b6424186b3fdcacc))
* *(server)* Prototype the nutrition rule sets as domain values ([181353eb](https://github.com/informedica/GenPRES/commit/181353eb2f419cd7ccf57029643a9b879bf44342))
* *(server)* The nutrition rule sets as domain values ([8bdef282](https://github.com/informedica/GenPRES/commit/8bdef28278c65dd0b531410dbcc692bb9b7fb8ec))
* *(server)* Prototype the patient mapper ([965b520e](https://github.com/informedica/GenPRES/commit/965b520eeb962a06462466a8cbe95d4b87e2bbac))
* *(server)* The patient mapper ([7adf399f](https://github.com/informedica/GenPRES/commit/7adf399f7de76e48856faa1b3e0ee919ed134c12))
* *(server)* Prototype the order context mapper ([b4b368c4](https://github.com/informedica/GenPRES/commit/b4b368c4cb46bc2322b90f5609cb444c8dd8686b))
* *(server)* The order context mapper ([86ba0048](https://github.com/informedica/GenPRES/commit/86ba0048c593c2d9a14baf7556b70b2a9a4330be))
* *(server)* Prototype the order plan and session mappers ([91e6bee3](https://github.com/informedica/GenPRES/commit/91e6bee3b2da5792f39e136d5bd0cb931d4f50f3))
* *(server)* The order plan and session mappers ([f5405f9f](https://github.com/informedica/GenPRES/commit/f5405f9f9b6df9b4647ce9b0c63d425bf9e2393c))
* *(server)* Prototype the order context switch-over ([7c5acbd0](https://github.com/informedica/GenPRES/commit/7c5acbd0299fd82e81772ae404833f4abac9b3ed))
* *(server)* The order context path on the domain-typed port ([72ea837b](https://github.com/informedica/GenPRES/commit/72ea837b39e93d3820a9776c43abf09018d814a1))
* *(server)* Prototype the order plan port on domain values ([24c9f452](https://github.com/informedica/GenPRES/commit/24c9f452c5e121e66793277b2eccb7388f6628b4))
* *(server)* Put the order plan port on domain values ([3389ace1](https://github.com/informedica/GenPRES/commit/3389ace1d4ed6f1a82a5a5e993fcf8964e42bf3e))
* *(server)* Prototype the session store on domain values ([bbd3fab4](https://github.com/informedica/GenPRES/commit/bbd3fab4d71034c9293f87eda1d1cdee3b1c1cc3))
* *(server)* Keep the session records and challenges on domain values ([4931ac94](https://github.com/informedica/GenPRES/commit/4931ac9427489cadfc71d2a17804ed7ded55eb37))
* *(server)* Prototype the session record on domain values ([463395f6](https://github.com/informedica/GenPRES/commit/463395f66b2cbb720d9b6912e49ed2394b82cc90))
* *(server)* Keep the session record on domain values ([c6212129](https://github.com/informedica/GenPRES/commit/c6212129e29ad8af82f404356ad7440d74938bd9))

### 🐞 Bug Fixes

* *(client)* Open the signed version on relaunch ([91b58845](https://github.com/informedica/GenPRES/commit/91b58845499de6df2d05b7de3158202b3f00a693))

    A relaunch or a reload opened an empty order plan instead of the signed
    version the Session opened with; the plan now opens on that version.
* *(genform)* Keep the patient lenses on Patient, read null fields safely ([8466cdf8](https://github.com/informedica/GenPRES/commit/8466cdf8ff2ae83f29e15864ef4d08d97c7d0ac0))
* *(genform)* Report the minimum-data failure beside parse errors ([8cabfcf5](https://github.com/informedica/GenPRES/commit/8cabfcf50d48380adf4d4e5aaeb24fa70fd16d91))
* *(genorder)* Read null Dto fields safely in the scenario Dtos ([037cbb4d](https://github.com/informedica/GenPRES/commit/037cbb4dc1ed594efd9545dde42b9809327656b7))
* *(genorder)* Read null Dto elements as unknown, never dereference ([01c7e1a7](https://github.com/informedica/GenPRES/commit/01c7e1a7d46adc5b5ed79c3c4d834bfaf505b8c4))
* *(genorder)* Guard null Dto roots, match every category ([5642a9f3](https://github.com/informedica/GenPRES/commit/5642a9f35a9fb8f355d005502920540e141c1797))
* *(server)* Recompute the totals when an order plan is opened ([c0b9ab16](https://github.com/informedica/GenPRES/commit/c0b9ab16b73ce17f06c76f32e3b8d4d6b0744c23))
* *(server)* Open from nothing when the newest version cannot be read ([520b1c21](https://github.com/informedica/GenPRES/commit/520b1c21c16ea2609e7ab9cd8aeb311aee1b00a9))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/fe813aff3152e9fb90d957bf5fbdcad63dde3053..2b354af1e3d5b43113c71b4b7ba76dfa47a111b9)</small></strong>

## 0.1.2-alpha.24 - 2026-09-16

### 🚀 Features

* *(api)* Draft the patient a draft becomes ([fe539071](https://github.com/informedica/GenPRES/commit/fe539071b689453b2aa0a999dc6cfa06329fc17e))
* *(api)* The patient a draft becomes ([7a0b0137](https://github.com/informedica/GenPRES/commit/7a0b0137254dabc3539d47ce43be3347971a55be))
* *(client)* Draft the term for what a draft is missing ([1a43dd42](https://github.com/informedica/GenPRES/commit/1a43dd424062b1ff06ee228fe55050965dde8f68))
* *(client)* The panel says what a draft is missing ([027f7141](https://github.com/informedica/GenPRES/commit/027f714147a5224873507a256b74ed60e4af4330))
* *(client)* Draft the terms for a missing dimension ([8ac411be](https://github.com/informedica/GenPRES/commit/8ac411be88814b67187b2e339f9e27fa2944298d))
* *(client)* The prescribing page says which dimension is missing ([0dd15f4e](https://github.com/informedica/GenPRES/commit/0dd15f4e57b6573b82a92a21ea202f9ba6aa3c2b))

### 🐞 Bug Fixes

* *(client)* Draft the estimate kept apart from the measured value ([3dfcb776](https://github.com/informedica/GenPRES/commit/3dfcb77608d6875ef64117e89ca3dcf906bf031b))
* *(client)* The estimate stays an estimate ([6485096e](https://github.com/informedica/GenPRES/commit/6485096ee26f310330380516fe5e3cc7892862d4))
* *(client)* The url's patient before its medication ([f2a5e06a](https://github.com/informedica/GenPRES/commit/f2a5e06ac1502edefe5bb714c2710a479c558c4a))
* *(client)* The notice names the value that is missing ([8c3e8c69](https://github.com/informedica/GenPRES/commit/8c3e8c69733909d3fa934842414528f22effa88e))
* *(server)* Draft the ingress where patient data enters ([421bdddc](https://github.com/informedica/GenPRES/commit/421bdddc827bf2e8ed3dd8344ab45aaaa86ab6fa))
* *(server)* A draft becomes a patient at the ingress, no data is none ([536b9276](https://github.com/informedica/GenPRES/commit/536b927654e00dac18c3a32dec18a103961fb5cd))
* *(server)* Every context's data at the ingress, and the reread ([175aa7f2](https://github.com/informedica/GenPRES/commit/175aa7f26c877f8303548b6684d148b1f9312d73))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/c815c7f092b179578db5d03204a7425bd4d20409..fe813aff3152e9fb90d957bf5fbdcad63dde3053)</small></strong>

## 0.1.2-alpha.23 - 2026-09-14

### 🐞 Bug Fixes

* *(client)* The patient and the filters rest while a request is in flight ([d991d315](https://github.com/informedica/GenPRES/commit/d991d31561aee6f175b8c2cd4a2c6c473216c4c5))
* *(client)* A patient change while a version opens keeps the version ([9ebdb875](https://github.com/informedica/GenPRES/commit/9ebdb8759f2f06af4797b4de7b61ffed0e0e8440))
* *(client)* A failed filter change goes back to the original ([f05f3bfa](https://github.com/informedica/GenPRES/commit/f05f3bfa81c8087b78f12c135912d0056a32e1df))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/a34c0cc0a759d492aedf62b8e4a57ab87c132a1e..c815c7f092b179578db5d03204a7425bd4d20409)</small></strong>

## 0.1.2-alpha.22 - 2026-09-14

### 🚀 Features

* *(api)* Draft the category on the order context ([1de4ac21](https://github.com/informedica/GenPRES/commit/1de4ac21dfe4a321d86a759b64090ba750a03d8f))
* *(api)* The category on the order context ([ad9db4f7](https://github.com/informedica/GenPRES/commit/ad9db4f7b06a3d126945d1e9bea5744bc02c36fc))
* *(api)* Draft the plan as its contexts ([623c4f3b](https://github.com/informedica/GenPRES/commit/623c4f3b845b8afd27a490f77370f98893d71481))
* *(api)* The plan is its contexts ([2ebd73f8](https://github.com/informedica/GenPRES/commit/2ebd73f85f5ca1f6e3b72bacf0bbb32d2f947a3d))
* *(api)* Draft AddOrder and RemoveContexts ([876c70e9](https://github.com/informedica/GenPRES/commit/876c70e9a409b4c2e13cae0808926eddb2b59438))
* *(api)* AddOrder and RemoveContexts ([c3e74b9c](https://github.com/informedica/GenPRES/commit/c3e74b9c682cc1e047e1c751df6c3d65e3629b23))
* *(api)* Draft the signed record over the contexts ([122fdd5d](https://github.com/informedica/GenPRES/commit/122fdd5dd419028bfb7ba26fa5b1f97b8057662d))
* *(api)* The signed record stores the contexts ([2d0f2bbf](https://github.com/informedica/GenPRES/commit/2d0f2bbfcb11f90817804b0081ae8a518d6d8804))
* *(api)* Draft the plan without a projection ([ba482e33](https://github.com/informedica/GenPRES/commit/ba482e337db4cb3cc15b1daafd8061ae8242852a))
* *(api)* Scenarios and Selected off the plan, Filtered as context ids ([6b0f22de](https://github.com/informedica/GenPRES/commit/6b0f22de8679ba5dcde5f57c3263fb2b0c33f317))
* *(client)* The pages on AddOrder and RemoveContexts ([f806e0e6](https://github.com/informedica/GenPRES/commit/f806e0e68ac97cb9d85bf3145dbce27b8e245084))
* *(client)* The order-plan state machine, not wired ([31b5fb63](https://github.com/informedica/GenPRES/commit/31b5fb63a4994e6628e7aa269e394e9777a57be9))
* *(client)* The order-plan machine wired ([bcf76353](https://github.com/informedica/GenPRES/commit/bcf76353eaa7f6d850426f94774a6da1ab3b18c2))
* *(client)* The order-context state machine, not wired ([48b99d19](https://github.com/informedica/GenPRES/commit/48b99d191444228eb1e147cf4f038bf94b1a64ff))
* *(client)* The order-context machine wired ([37d7cced](https://github.com/informedica/GenPRES/commit/37d7cced28a5a8d0cb0f2ec1437151c91e6a8be3))

### 🐞 Bug Fixes

* *(client)* Route AddOrder and RemoveContexts as plan changes ([73a21c01](https://github.com/informedica/GenPRES/commit/73a21c018b14f88f203febe3211fcb7db396bbc4))
* *(client)* Drop a plan answer over another patient; no prescribe while busy ([b7272d52](https://github.com/informedica/GenPRES/commit/b7272d52bdb237930ef01e1845af685e965053eb))
* *(client)* Grey the plan's row checkboxes while the plan is busy ([8cf87d9c](https://github.com/informedica/GenPRES/commit/8cf87d9c8783f1f127f8fc3d9e2c712b0b53d4b2))
* *(client)* Check interactions on every answered plan ([38591e77](https://github.com/informedica/GenPRES/commit/38591e77b8e249787e5effda6b1a8c33f314dc16))
* *(client)* Withdraw only the interactions notice; rest the step buttons while loading ([b1bfa098](https://github.com/informedica/GenPRES/commit/b1bfa098a66573df516f6d5a122c232bf54eee5c))
* *(client)* A refused workbench command restores the context last evaluated ([8c0cd369](https://github.com/informedica/GenPRES/commit/8c0cd36908a08890da9f8bd278f95cc426c1bb21))
* *(client)* A patient change keeps the selection in flight; a refusal restores the pages too ([7f93c29c](https://github.com/informedica/GenPRES/commit/7f93c29c6d24a4374de56b5f1cc61103efa2d888))
* *(server)* Admit any number of electrolyte and glucose lines ([83021440](https://github.com/informedica/GenPRES/commit/83021440c764987e2f0ef949c86abdd9c7297621))
* *(server)* Sign only orders the contexts hold; the newest open wins ([b5e81670](https://github.com/informedica/GenPRES/commit/b5e81670f5a7c525de89aa5cca794e8c42970f7a))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/edfa4e893e931b13bf32d676e6ee62c828302fe8..a34c0cc0a759d492aedf62b8e4a57ab87c132a1e)</small></strong>

## 0.1.2-alpha.21 - 2026-09-12

### 🚀 Features

* *(client)* Log in, read logs and reload through processAdmin ([3b7604e4](https://github.com/informedica/GenPRES/commit/3b7604e4361a2cd3112bf8dfd76cb44986c67e60))
* *(client)* The nutrition page on the one plan ([a1f8463b](https://github.com/informedica/GenPRES/commit/a1f8463bbad19c09038db63142381314da77de7c))
* *(server)* Draft the admin command family under the token ([36908ffa](https://github.com/informedica/GenPRES/commit/36908ffa961725a364cc4f17fd12f50f6efdb360))
* *(server)* Serve the admin commands under the token ([7e56b7e9](https://github.com/informedica/GenPRES/commit/7e56b7e920b3aacd7d74dd8b9bb1ed3455a9d132))
* *(server)* Draft the generic envelope and the computing wrapper ([834dc110](https://github.com/informedica/GenPRES/commit/834dc11063e511aeeab31882a90b1ef8bf99e49a))
* *(server)* Draft the formulary and parenteralia members ([f5a1c5fe](https://github.com/informedica/GenPRES/commit/f5a1c5fe37df92151c5e523ac79f0f0ee4ebf599))
* *(server)* Draft the interaction member with its own gate ([83fe7d28](https://github.com/informedica/GenPRES/commit/83fe7d28b4bf25fb17d9baa9222ca8baf329ede0))
* *(server)* Draft the one plan, nutrition included ([2a32b880](https://github.com/informedica/GenPRES/commit/2a32b8805bfa0783cc5d3979a49054b866211399))
* *(server)* Serve the one plan, nutrition included ([74eda6d1](https://github.com/informedica/GenPRES/commit/74eda6d116bf2e0c529bbe131f1958f45b00f161))

### 🐞 Bug Fixes

* Ignore claude generated patch files ([20a004da](https://github.com/informedica/GenPRES/commit/20a004da30ebbb54aaf5a1b6cc2e5766ba37b58d))
* *(client)* Correlate admin answers and settle the reload on its refresh ([cda5ad63](https://github.com/informedica/GenPRES/commit/cda5ad637239261656486b3180c74af293a68a38))
* *(client)* Keep the plan a refused change was made with ([fbf9e9b6](https://github.com/informedica/GenPRES/commit/fbf9e9b637a0f98f9528c3f3d6cbdfb00535354c))
* *(client)* Report the plan command as sent, not as made ([8f73a777](https://github.com/informedica/GenPRES/commit/8f73a7779db57488945a3daf44962b3ace19a534))
* *(server)* Answer a failed reload with its messages ([2e0716c5](https://github.com/informedica/GenPRES/commit/2e0716c5cff615f23988ae5263fcb9fdb8864863))
* *(server)* Let an open command pass without asking the provider ([963e02f1](https://github.com/informedica/GenPRES/commit/963e02f1481c808bac9919d94b748a7e35dd898b))
* *(server)* Keep the plan's views in step and an evaluation's error ([f0f8adbe](https://github.com/informedica/GenPRES/commit/f0f8adbedb9c44f1c362b268e5384549347850b9))
* *(ui)* Disable the plan's delete while a change is under way ([009fa66a](https://github.com/informedica/GenPRES/commit/009fa66adab2fe8ff71af57f892d13e0e0b79453))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/cb796b265040c6914042349e3ab93f11ea4b6c59..edfa4e893e931b13bf32d676e6ee62c828302fe8)</small></strong>

## 0.1.2-alpha.20 - 2026-09-11

### 🚀 Features

* *(server)* Draft the signed patient at open (#640) ([10ba9a69](https://github.com/informedica/GenPRES/commit/10ba9a692970b5b2a10372bd3f59a1137388e4b3))
* *(server)* Open the Session on the signed patient data (#640) ([1753049f](https://github.com/informedica/GenPRES/commit/1753049f4a0c4ac971748e29f523a3b867ff9f08))
* *(server)* Draft the signed patient at the commit (#640) ([e9a85966](https://github.com/informedica/GenPRES/commit/e9a8596665afdd4258e85b4eab3e7a2e91918e95))
* *(server)* Keep the signed patient at the commit (#640) ([636aacc1](https://github.com/informedica/GenPRES/commit/636aacc12ead1b566cf949e32e57a8e855382313))

### 🐞 Bug Fixes

* *(server)* Take the reading at the challenge into the Session (#640) ([103b987c](https://github.com/informedica/GenPRES/commit/103b987c717e671f7740a0839b6c48a9b2803617))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/73fdfcf45f7a4bdd918dd304b397f818e5a71bb8..cb796b265040c6914042349e3ab93f11ea4b6c59)</small></strong>

## 0.1.2-alpha.19 - 2026-09-11

### 🚀 Features

* *(client)* Draft the moved-on notice terms (#635) ([b7e2be12](https://github.com/informedica/GenPRES/commit/b7e2be12eeae7848201efc302c512977fefa5b3f))
* *(client)* Tell that the record moved on and offer the newest version (#635) ([95615286](https://github.com/informedica/GenPRES/commit/95615286770550acf017dbdd3b74042c3a72d20e))
* *(server)* Draft the request and reply envelopes (#635) ([ce46cf90](https://github.com/informedica/GenPRES/commit/ce46cf90dddd5697d44928c9b1efd7d6e4d9ce10))
* *(server)* Carry the OpenedToken and the notice on Compute (#635) ([c15999a0](https://github.com/informedica/GenPRES/commit/c15999a0f7a4ade934caaa0cfdfe97a1f91ac9da))
* *(server)* Draft the head into the cart at open (#635) ([fed6c7f7](https://github.com/informedica/GenPRES/commit/fed6c7f7e29cecb698183bf42243be689717ca0d))
* *(server)* Open the Session on the record's version (#635) ([3383ae47](https://github.com/informedica/GenPRES/commit/3383ae473b32cf541fa3713f51ebf181d73317b1))
* *(server)* Draft opening the version the notice named (#635) ([6eb67748](https://github.com/informedica/GenPRES/commit/6eb67748fa9b55bf609cc00204201bed8175c9a5))
* *(server)* Open the version the notice named (#635) ([c08b5e4f](https://github.com/informedica/GenPRES/commit/c08b5e4fb6fccefcec3fa32bbef27d715312825a))

### 🐞 Bug Fixes

* *(client)* Build the restored cart over the normalized patient (#635) ([c2e7f21f](https://github.com/informedica/GenPRES/commit/c2e7f21fa1e25fa04374474ac585595dc91fa453))
* *(client)* Land a Reopened answer only on the Session that asked (#635) ([31fafdd5](https://github.com/informedica/GenPRES/commit/31fafdd5454c920928f654daace7bc156968b8cf))
* *(client)* Order the moved-on notice by version, correlate it by token (#635) ([a7c59be9](https://github.com/informedica/GenPRES/commit/a7c59be9180d0b4f6c84e19b09da004eb31dfe12))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/e52af269e03c63b98afd41e901d08dbfc75c945e..73fdfcf45f7a4bdd918dd304b397f818e5a71bb8)</small></strong>

## 0.1.2-alpha.18 - 2026-09-11

### 🚀 Features

* *(api)* The signing terms (#622) ([220df51d](https://github.com/informedica/GenPRES/commit/220df51dc76404fc3c0a6bafc950aec15ba4ce27))
* *(client)* The signing machine and its texts (#622) ([25252cff](https://github.com/informedica/GenPRES/commit/25252cff2c6dcec08827b01f5b264c81d5953983))
* *(client)* Sign the order plan with the PIN (#622) ([4a8f4c6e](https://github.com/informedica/GenPRES/commit/4a8f4c6e09df1160773437bd6c61ce011bda3fc3))
* *(server)* Draft the record and the credential lock (#622) ([4a12ab01](https://github.com/informedica/GenPRES/commit/4a12ab0164f8ec55df94e5293240abe21db55230))
* *(server)* Keep the record and lock the credential (#622) ([12d2d2fa](https://github.com/informedica/GenPRES/commit/12d2d2fac66bd42476944955510b726fb84f443f))
* *(server)* Draft the signing challenge (#622) ([6c1c22b4](https://github.com/informedica/GenPRES/commit/6c1c22b4ad6bb4db3811cca296071faa58ee4d4b))
* *(server)* Tell changed patient data as a notice (#622) ([8e928224](https://github.com/informedica/GenPRES/commit/8e92822400a8512cbf8e5cc2571cae1bf3579440))
* *(server)* Issue the signing challenge (#622) ([2483b701](https://github.com/informedica/GenPRES/commit/2483b701d1de70e80fd9100672dc8bf6e3cb9fa1))
* *(server)* Draft the commit of a signature (#622) ([294bc896](https://github.com/informedica/GenPRES/commit/294bc896fce68437d9d7882f849a2e8e0b7c92fb))
* *(server)* Commit a signature (#622) ([454467ea](https://github.com/informedica/GenPRES/commit/454467ea9f7795ed2dafbe18e04abbe57a687601))
* *(server)* Draft a second stub Prescriber (#622) ([799cb7ee](https://github.com/informedica/GenPRES/commit/799cb7ee9876c3ebbe423c1faf9365c62555e413))
* *(server)* A second stub Prescriber for Rule 20 (#622) ([0f073995](https://github.com/informedica/GenPRES/commit/0f073995621f9b49e05165c025368a13eeebaab8))

### 🐞 Bug Fixes

* *(client)* Retry a lost Submission under the same key (#622) ([16f8d6f4](https://github.com/informedica/GenPRES/commit/16f8d6f4108aa7e111d94d443ab48a1870aa2a33))
* *(client)* Land a signing answer only on its request (#622) ([1dfdcf39](https://github.com/informedica/GenPRES/commit/1dfdcf39a3206bc54e196bd3ea28fa0fbde6f98c))
* *(server)* Cap the credential lock at a day (#622) ([a75fde28](https://github.com/informedica/GenPRES/commit/a75fde28d1a299125fe10c65fe798ddbc2b662b5))
* *(server)* A data notice drops the standing challenge (#622) ([75ceaafd](https://github.com/informedica/GenPRES/commit/75ceaafd576269cf13c3e91b6c90ae9e66c6d6e3))
* *(server)* Refuse a plan naming an order twice, mail best effort (#622) ([1c17ff0c](https://github.com/informedica/GenPRES/commit/1c17ff0cf8c837b8901e46c9db4c404c06cf7672))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/e7a6aa839014b2d735cca587cc42001af83789ab..e52af269e03c63b98afd41e901d08dbfc75c945e)</small></strong>

## 0.1.2-alpha.17 - 2026-09-10

### 🚀 Features

* *(client)* The enrolment form on the session gate ([4bc7c13a](https://github.com/informedica/GenPRES/commit/4bc7c13a8cd753c43887f0422c00b2aab39d2767))
* *(server)* Draft the credential store and the mail stub ([4c42108c](https://github.com/informedica/GenPRES/commit/4c42108c046243d2e9c78e8b6fc442f58ca35e15))
* *(server)* Keep the PIN in a credential store, add the mail stub ([c6ee6571](https://github.com/informedica/GenPRES/commit/c6ee657129cf55ccdec8643cbe4c62801035e274))
* *(server)* Draft the suspended launch and the PIN supply ([1779532f](https://github.com/informedica/GenPRES/commit/1779532f0b5e948de8460d48cd86cf8d9f6863be))
* *(server)* Suspend the launch at the PIN question and take the PIN ([3a2ae13d](https://github.com/informedica/GenPRES/commit/3a2ae13dbcfb65aee0f71194fb37cd23578532c8))

### 🐞 Bug Fixes

* *(server)* Ask the registry again when the PIN is supplied ([acf1ce7c](https://github.com/informedica/GenPRES/commit/acf1ce7c1d3f89f56ae91fcf1146ae4e82817966))
* *(ui)* Clear the enrolment fields, hide a stale refusal on edit ([374cb301](https://github.com/informedica/GenPRES/commit/374cb30196a026098f7a186ded521a14cd0d4ee1))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/ca55f59b8a6e16a11376a03479f034311955c405..e7a6aa839014b2d735cca587cc42001af83789ab)</small></strong>

## 0.1.2-alpha.16 - 2026-09-10

### 🚀 Features

* *(api)* Initial session interaction scaffold ([d33a5127](https://github.com/informedica/GenPRES/commit/d33a5127e11f6e64fb17a2a4d5835c388eaaf80e))
* *(api)* Implement token redeem logic ([dab4f763](https://github.com/informedica/GenPRES/commit/dab4f7637f5b9c2f838266089a21dd89d4fedd5e))
* *(api)* Better docs for parseSessionInfo ([62cce32a](https://github.com/informedica/GenPRES/commit/62cce32a8c911ffdf947196436673ea4f25b8615))
* *(api)* Restructure token exchange and show progress in UI ([7175f1fe](https://github.com/informedica/GenPRES/commit/7175f1fe0dc3be123904443741de4a76f8865906))
* *(api)* Add launch and session commands with a session cookie ([2271ee90](https://github.com/informedica/GenPRES/commit/2271ee904fd5ba174f461bd54dba7be9f0ae17c9))
* *(client)* Erase the launch from URL and history ([927a324c](https://github.com/informedica/GenPRES/commit/927a324cb398e7d9236f76c48ba7f781b17cc3a2))
* *(client)* Draft the session state machine ([85b6b482](https://github.com/informedica/GenPRES/commit/85b6b482f947310b4b26cd943edb7de4fd988128))
* *(client)* Add the session state machine ([c202f8ca](https://github.com/informedica/GenPRES/commit/c202f8ca675f6d66200ae44a07ebdb7de93d3474))
* *(client)* Add the browser key pair for the launch ([34b159ef](https://github.com/informedica/GenPRES/commit/34b159efd8c6786d1d9aa1011a44e9d55e7e2678))
* *(client)* Wire the launch session into the app ([8696b077](https://github.com/informedica/GenPRES/commit/8696b077de8c3b9c7d44eac68ebe5b065bcdd68c))
* *(client)* Localise the session gate and session menu ([1f44c305](https://github.com/informedica/GenPRES/commit/1f44c305396dd3e9d19d03e4eeb2a385236be5ec))

    The session gate and the session menu are localised through the
    Localization sheet (22 new terms, English and Dutch rows).
* *(server)* Draft session contract and in-memory launch stub ([7cfd9687](https://github.com/informedica/GenPRES/commit/7cfd9687e8743aea45fa20bbba8ddc00534108a8))
* *(server)* Migrate session contract and launch stub to source ([ec34470b](https://github.com/informedica/GenPRES/commit/ec34470b6167fc8e89a16907f12c395d49b56522))
* *(server)* Draft launch and session command families ([7ccd710b](https://github.com/informedica/GenPRES/commit/7ccd710b70386f2c7e76fc2ffbebdaaf37e03d5b))
* *(server)* Default UI language from GENPRES_LANG ([5e3c638d](https://github.com/informedica/GenPRES/commit/5e3c638d528b06c22a2995d78e519c05e425358d))

    `GENPRES_LANG` sets the default UI language; the client keeps the
    chosen language across navigations and shows the demo suffix again.
* *(server)* Seal the Launch and serve a stub LaunchScript page ([484a1744](https://github.com/informedica/GenPRES/commit/484a1744ee6d64fe4686fad9a28bef16cde91e24))

    Development servers serve a stub LaunchScript page at /stub/launch
    that mints a sealed Launch; the session stub verifies the seal, the
    lifetime and the nonce.
* *(server)* Run the identity hop over a stub IdentityProvider ([9f50d3cf](https://github.com/informedica/GenPRES/commit/9f50d3cfc8da0377c1e54af1316628e652280492))

    Development servers run the launch's identity hop end to end through a
    stub IdentityProvider and UserRegistry.
* *(server)* Choose the identity on the stub launch page ([5c8c03b1](https://github.com/informedica/GenPRES/commit/5c8c03b188fa426610de0d399e337a3ca09cc06d))
* *(server)* Tell the user once when a newer launch ended their session ([7cc21ff1](https://github.com/informedica/GenPRES/commit/7cc21ff1f8cc9fde967f456ed06db11e68f0178b))

    A user whose session was replaced by a newer launch is told so once at
    the next request, and can continue without a launch.
* *(ui)* Show the session user in the title bar with a close action ([414b17de](https://github.com/informedica/GenPRES/commit/414b17de95750f99597cef7f69944c991468e7c2))
* *(ui)* Add the session gate modal ([d16a68a8](https://github.com/informedica/GenPRES/commit/d16a68a849bf3af71c81f699cbad10c5fbe60e39))

### 🐞 Bug Fixes

* *(client)* Land Closed only on a Closing session ([c6b03a2a](https://github.com/informedica/GenPRES/commit/c6b03a2ab5ded6b625136300cf236440e89f7246))
* *(client)* Prune private keys by age, not by identity ([9ae54bc1](https://github.com/informedica/GenPRES/commit/9ae54bc19995228313ed6da90ec8f3d3736e8782))
* *(client)* Keep the session open when a close never reaches the server ([9e453aa3](https://github.com/informedica/GenPRES/commit/9e453aa374898a12d1f9242c7979757358478a2a))
* *(client)* Report a failed close only for the closing session ([d359a72f](https://github.com/informedica/GenPRES/commit/d359a72fe401d7b38c706f94a23df19119028dbd))
* *(server)* Read session stub state under the lock ([4a115319](https://github.com/informedica/GenPRES/commit/4a1153199bf6de3c25a8a6727d21627ee1fe510a))
* *(server)* Secure the session cookie behind the proxy, delete on failed close ([f0011083](https://github.com/informedica/GenPRES/commit/f0011083ebd213e6de522c2e94239f8e6d5093fd))
* *(server)* Start production without a password ([8d65941a](https://github.com/informedica/GenPRES/commit/8d65941aec141b12ae1986d2ef3a4461bf7ac267))

    Production mode without an admin password starts with admin operations
    disabled and a warning instead of refusing to start; a password
    shorter than 16 characters still refuses.
* *(server)* Log the stub launch page like the api ([0a89c299](https://github.com/informedica/GenPRES/commit/0a89c29961b4cfe3bd1bd1809810c11a5fd8571d))
* *(server)* Log each request once ([aca218e4](https://github.com/informedica/GenPRES/commit/aca218e446b9d2e472b7c08c5c292a76ff48aa93))
* *(server)* One state cookie per hop, no dead cookie on replay ([f0a9d210](https://github.com/informedica/GenPRES/commit/f0a9d210981b4b7135b553b3dad4296d17661c86))
* *(server)* Keep an ending until the browser stops asking ([1afb3146](https://github.com/informedica/GenPRES/commit/1afb3146996418ddb4280a960eabb299376764fa))
* *(server)* Keep an ending as long as the sessions ([1cb9e34d](https://github.com/informedica/GenPRES/commit/1cb9e34d2e0822543539197b92b47b880fde5899))
* *(server)* The client acknowledges an ending with a close ([0fcd1cc8](https://github.com/informedica/GenPRES/commit/0fcd1cc8ee754387e52fee76f5b27e4a449e29df))
* *(ui)* Make the session trigger a labeled, clipped button ([756f66e3](https://github.com/informedica/GenPRES/commit/756f66e3b3f35942ac51ada71ed090e382f42140))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/0b45499c06cfd59afc84db0914e7453df2119e9c..ca55f59b8a6e16a11376a03479f034311955c405)</small></strong>

## 0.1.2-alpha.15 - 2026-09-07

### 🐞 Bug Fixes

* *(docker)* Exit the container when the server refuses to start ([987cc27f](https://github.com/informedica/GenPRES/commit/987cc27fa0b26c58d555daf4fe3d9afaba6035e5))

    A refused start-up (GENPRES_PROD=1 without a valid GENPRES_PASSWORD, or
    no GENPRES_URL_ID) left the container running with nothing listening.
    The image now runs tini as PID 1 and the server exits with code 1, so
    `docker compose` and orchestrators see the failure.

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/227434d000b816740c7f238275b444fe2859c692..0b45499c06cfd59afc84db0914e7453df2119e9c)</small></strong>

## 0.1.2-alpha.14 - 2026-09-07

### 🐞 Bug Fixes

* *(server)* Send Cache-Control so a deploy replaces the cached client ([6e601650](https://github.com/informedica/GenPRES/commit/6e60165046c14d6f38ae5ba3f11f646bf7a55dfc))

    The server now sends Cache-Control headers, so a browser picks up a new
    GenPRES version on a plain reload instead of keeping the previous client.
* *(server)* Only mark successful asset responses immutable ([37d67852](https://github.com/informedica/GenPRES/commit/37d67852f18e5812b6bb35e1f3b2e3adae608742))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/3a9f2c85c8db1669e8b505d39525440b87cb5446..227434d000b816740c7f238275b444fe2859c692)</small></strong>

## 0.1.2-alpha.13 - 2026-09-07

### 🐞 Bug Fixes

* *(config)* Seed .env from .env.example on run ([a1ce0c30](https://github.com/informedica/GenPRES/commit/a1ce0c3048946ab26c58aec4a719d7b3923b11fe))

    `dotnet run` on a fresh clone now creates `.env` from `.env.example`
    (public demo sheet, demo mode) instead of failing on a missing
    `GENPRES_URL_ID`.
* *(config)* Ship .env.example with empty password ([481b07dc](https://github.com/informedica/GenPRES/commit/481b07dc1021171ceeea042849bde6a3d4861467))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/5235dee77dbc2e8d5d4dae368e9de2037597ecc2..3a9f2c85c8db1669e8b505d39525440b87cb5446)</small></strong>

## 0.1.2-alpha.12 - 2026-09-05

### 🚀 Features

* *(docker)* Let ShipIt bump the compose image tag on release ([7b23850f](https://github.com/informedica/GenPRES/commit/7b23850f9cccd479d43cb92d5567d3e2cb6bdebe))

    `docker compose up -d` now runs the current release by default; the tag
    in `compose.yaml` is maintained by the release PR. `GENPRES_IMAGE_TAG`
    in `.env` is only needed to pin a different version.

### 🐞 Bug Fixes

* *(docker)* Default image to demo mode, add compose.yaml ([a9d133eb](https://github.com/informedica/GenPRES/commit/a9d133eb6285e8cb933937017ee51d34eef24089))

    The Docker image now starts a working demo with no environment variables
    (`GENPRES_PROD=0`, public demo sheet ID). Production is an explicit opt-in:
    `GENPRES_PROD=1`, the production `GENPRES_URL_ID`, a 16+ character
    `GENPRES_PASSWORD` and a `data/cache` bind mount. A repo-root
    `compose.yaml` wires all of this from `.env`.
* *(docker)* Ship demo sheet ID in .env.example, fall back in compose ([579c497a](https://github.com/informedica/GenPRES/commit/579c497a5f419ee6e5b10f41d7753c02ce983f26))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/e4adc399573cc44080db1fd2a1531c90fd828140..5235dee77dbc2e8d5d4dae368e9de2037597ecc2)</small></strong>

## 0.1.2-alpha.11 - 2026-09-05

### 🐞 Bug Fixes

* *(server)* Stop serialising requests through domain agents ([9f96e280](https://github.com/informedica/GenPRES/commit/9f96e280c5d9768cd78ecbcbbc63f7a6f3ee23a8))

    API commands are no longer serialised per domain through
    MailboxProcessor agents; concurrent requests are processed in
    parallel via the direct adapters.
* *(server)* Remove the unused agent adapters ([ba016a31](https://github.com/informedica/GenPRES/commit/ba016a31348c4823a5a3c14d7ad634764ab0db3a))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/e74fbf4d11688f801f9a8c84e2d0cdedcd5aec43..e4adc399573cc44080db1fd2a1531c90fd828140)</small></strong>

## 0.1.2-alpha.10 - 2026-09-05

### ⚡ Performance Improvements

* *(genorder)* Memoise getEquations once instead of per call ([8781158c](https://github.com/informedica/GenPRES/commit/8781158cf54687ddc8d58d1a425d0e89ac4738b1))
* *(genorder)* Keep getEquations an argument-taking function ([06ca0d19](https://github.com/informedica/GenPRES/commit/06ca0d199bb14462936a0fb163cdd4feb623ee08))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/adeee27fb3aedc85eaa5a0d88236510876a87e85..e74fbf4d11688f801f9a8c84e2d0cdedcd5aec43)</small></strong>

## 0.1.2-alpha.9 - 2026-09-05

### 🐞 Bug Fixes

* *(genform)* Degrade gracefully when Kinderformularium is unreachable ([e790e378](https://github.com/informedica/GenPRES/commit/e790e37819b1f839e2547dd900ef78853b2f8f67))

    Dose-rule markdown no longer fails when kinderformularium.nl is
    unreachable; the NKF link falls back to "*Lokaal*" and the outage shows
    in the resource messages. Farmacotherapeutisch Kompas links now point
    at the right page.
* *(genform)* Make NKF link lookup atomic and label-safe ([fff4d3af](https://github.com/informedica/GenPRES/commit/fff4d3aff340efaa424aa1ccd4649a31ace25ced))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/ec537a2a1fde2a3cdfc0bb1eec5ba9d65a99208f..adeee27fb3aedc85eaa5a0d88236510876a87e85)</small></strong>

## 0.1.2-alpha.8 - 2026-09-05

### 🐞 Bug Fixes

* *(genform)* Fix eager evaluation that perform IO (issue #523) ([45c40e1f](https://github.com/informedica/GenPRES/commit/45c40e1f965a237b8d61a0708e4297b3e992d28a))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/f965ea6d0425ccbe582d2ed316a429d4193b1366..ec537a2a1fde2a3cdfc0bb1eec5ba9d65a99208f)</small></strong>

## 0.1.2-alpha.7 - 2026-09-01

### 🐞 Bug Fixes

* *(client)* Render multi item dose ranges correctly ([7b54b68d](https://github.com/informedica/GenPRES/commit/7b54b68d8037f4a1188e880b0a00a8a4ecf48a06))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/1bf876330c71a01a426d38cc7d05070bcc0eb42d..f965ea6d0425ccbe582d2ed316a429d4193b1366)</small></strong>

## 0.1.2-alpha.6 - 2026-08-25

### 🐞 Bug Fixes

* *(github)* Fold + to - in Docker version tags ([811bacc0](https://github.com/informedica/GenPRES/commit/811bacc013da55c925f3189729aa99d85b0c2269))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/2947fa1ce71ba169b1cc4a129e45b00905fb1f79..1bf876330c71a01a426d38cc7d05070bcc0eb42d)</small></strong>

## 0.1.2-alpha.5 - 2026-08-19

### 🐞 Bug Fixes

* *(github)* Qualify the release trigger and check the tag target ([4cbf03e3](https://github.com/informedica/GenPRES/commit/4cbf03e3a9723d66e81a40a46070b5a51f977411))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/cdb89479f61b892606976b0b2df2813f93bebe71..2947fa1ce71ba169b1cc4a129e45b00905fb1f79)</small></strong>

## 0.1.2-alpha.4 - 2026-08-17

### 🐞 Bug Fixes

* *(config)* Correct ShipIt changelog escape-hatch guidance ([c8f1e4f3](https://github.com/informedica/GenPRES/commit/c8f1e4f36a06975930c672e16c0e5c555b49f9c4))

    Corrected the documented `=== changelog ===` escape hatch: it is read from the
    commit message body rather than the pull request body, requires a closing
    marker, and cannot add an entry for a `docs`, `build`, or `chore` commit.

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/15c23b4fe95ded5f9501c970390d5344f56d103e..cdb89479f61b892606976b0b2df2813f93bebe71)</small></strong>

## 0.1.2-alpha.3 - 2026-08-15

### 🐞 Bug Fixes

* *(server)* Call getTotals from initNutritionPlan ([11997a0f](https://github.com/informedica/GenPRES/commit/11997a0f154fe0f8f6016d802f712d861d13e7c4))
* *(server)* Call getTotals in addNutritionContext ([3e8a10bb](https://github.com/informedica/GenPRES/commit/3e8a10bbadd861790100dcfadde8d4756d9c2102))
* *(server)* GetTotals from removeNutritionContext ([825b4bba](https://github.com/informedica/GenPRES/commit/825b4bba1a92faa9d9a67799dbc90291cd6d8e3d))
* *(server)* GetTotals updateNutritionOrderContext ([577c9724](https://github.com/informedica/GenPRES/commit/577c9724a446be03bc2eff49f4589f5219e3eb7a))
* *(server)* GetTotals in selectNutritionOrde[...] ([d2320a70](https://github.com/informedica/GenPRES/commit/d2320a70d8cf80f7772421844d76cbca4a20ceba))
* *(server)* Call getTotals in navigateNutrit[...] ([0751845a](https://github.com/informedica/GenPRES/commit/0751845a1827fdd0d425d0f6a79bcbe4e150cd42))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/cb62fc9866f582e3124d8b84ec03e198934587ac..15c23b4fe95ded5f9501c970390d5344f56d103e)</small></strong>

## 0.1.2-alpha.2 - 2026-08-14

### 🐞 Bug Fixes

* *(config)* Pin .NET SDK to a single feature band ([5d73633d](https://github.com/informedica/GenPRES/commit/5d73633ddcf2a9080c8b034952ee998c001c89d0))
* *(docker)* Pin build-stage SDK to match global.json's band ([a4fbd4f1](https://github.com/informedica/GenPRES/commit/a4fbd4f138b9e4f342b90ff3c61959feb2bfdbc5))
* *(server)* Call getTotals from updateOrderPlan ([03afaf87](https://github.com/informedica/GenPRES/commit/03afaf87d0c4cd80e27de098f3dd6c997808af04))
* *(server)* Call getTotals from filterOrderPlan ([cedf8d0a](https://github.com/informedica/GenPRES/commit/cedf8d0ae29648cc98455ce4f0511db30128f9ce))

<strong><small>[View changes on Github](https://github.com/informedica/GenPRES/compare/a1dfeaab1beb24b05d5443504b22c0dbf7f5edde..cb62fc9866f582e3124d8b84ec03e198934587ac)</small></strong>

## [Unreleased]

### Fixed

* **GenFORM/ZForm (dose check)**: Align `Informedica.GenForm.Lib.Check` with the Z-Index *Implementatierichtlijn Doseringscontrole* V-5-0-1, resolving 9 review findings (see `docs/code-reviews/genform-check-vs-ir-doseringscontrole-v5-0-1.md`). **Safety:** `maximizeDosages` now builds the merged **absolute** ceiling from the absolute ranges (was the norm ranges — BUG-B, which collapsed the hard ceiling when ≥2 dosages merged); the unconditional ±10% margin is replaced by a one-sided, provider-configurable margin (default 120%, `CheckConfig.MarginUpper`) that is **suppressed for narrow-therapeutic-index substances** (GPRISC = `*`, now carried through `ZForm.Dosage.HighRisk` from the source G-Standaard rule — HIGH-1). Other fixes: dose-check signals are graded by `Severity` (advisory norm-max → orange `Warning`, absolute-max → red `Alert`, unit mismatch → blue `Caution`) so the Formulary dose-check UI distinguishes advisory from serious breaches (MEDIUM-2, server-side mapping in `ServerApi.Services.DoseCheck.build`; no client/Shared changes); BSA→kg→absolute limit-selection priority (MEDIUM-1, also fixes BUG-A reading the m² absolute limit from the wrong dosage); infusion-rate checks tagged out-of-scope per IR 1.3.2 (HIGH-2); G-Standaard age normalised months→days at 30 d/mo (MEDIUM-3); interchangeable frequency time units and granular frequency messages (LOW-3/LOW-4). Adds 11 GenFORM + 3 ZForm unit tests.

### Added

* **CI/Build (#234)**: Wire up EasyBuild.ShipIt release automation. `CHANGELOG.md`'s front matter gains an `xml` updater (`Directory.Build.props`, `/Project/PropertyGroup/Version`) so ShipIt's computed version now writes directly into the file `dotnet run CheckVersions` checks against, replacing the hand-edited `<Version>`. New `.github/workflows/release.yml` runs ShipIt on every push to `master`, opening/updating a draft release PR — a separate workflow from `build.yml` so a ShipIt failure can never block the test/format matrix. Retires Repo Assist's Task 8 ("Release Preparation") in `.github/workflows/repo-assist.md` in the same change, so only one bot ever proposes a release PR. **Manual follow-up required**: enable *Settings → Actions → General → "Allow GitHub Actions to create and approve pull requests"* before `release.yml` can open PRs (documented in `DEVELOPMENT.md`); `.github/workflows/repo-assist.lock.yml` also needs regenerating via `gh aw compile` on a machine with a working `gh-aw` extension — this environment's copy is version-mismatched against the committed lock file and its upgrade path is blocked by a Windows file lock, so the compile wasn't run here
* **Docs (MDR)**: Add ADR-0021 — `docs/mdr/design-history/0021-build-system-versioning-and-release.md` documents the build-system versioning and release automation design for issue #234: adopts EasyBuild.ShipIt for version derivation, changelog generation, and release-PR creation (replacing Repo Assist's manual Task 8), requires switching the default merge method to squash-only, splits the `Build` FAKE target into `ServerBuild`/`ClientBuild`, and defers Docker-image-on-release and auto-generated API docs to separate follow-up issues; accompanying implementation plan at `docs/implementation-plans/234-improve-build-system.md`
* **Docs (Roadmap)**: Add W2 core architecture review status analysis — `docs/roadmap/w2-core-architecture-review.md` tracks progress toward the W2 workshop goals: domain model validation (🔄 partial — MDR docs, stability analysis, GenFORM 131+ scenarios), constraint solver optimisation (🔄 partial — ADR-0017, PRs #166 #220 #230 #233 #238 #249 complete as prototypes, production migration pending), unit of measure framework (✅ complete — `Informedica.GenUnits.Lib`), and performance benchmarking (✅ complete — PR #166 solver throughput benchmarks); includes a remaining work checklist covering `LRUSolverIntegration.fsx` and `LoopDetect.fsx` production migration and domain model gap analysis (PR #351)
* **Docs (Domain)**: Update GenSOLVER domain document with cycle detection and LRU memoisation — section 7 (Variable Propagation and Solving Strategy) expanded with a cycle-detection paragraph describing the state-fingerprint-based `CycleDetector` that terminates gracefully with a typed `TerminationReason` (`CycleDetected` / `PotentialStall` / `HardLimit`); section 9 (Technical Architecture) gains a "Session-Level LRU Memoisation" subsection documenting the `LRUCache` prototype, canonical key remapping for cross-patient cache sharing, thread-safety design, and status (prototype pending production integration per ADR-0017); cross-references added to ADR-0017 (since retired) and the [GenSOLVER Stability Analysis](docs/domain/gensolver-stability-analysis.md) (PR #349)

* **Docs (MDR/Requirements)**: Fix Greptile P2 issues in `software-requirements.md` (follow-up to PR #343) — removes duplicate DEVELOPMENT.md reference, replaces mutable `.fsx` script paths with stable ADR document references (`0020-fhir-r4-ehr-integration.md`, `0018-nlp-dose-rule-extraction.md`), and unifies version-block formatting between document header and footer (PR #346)

* **Docs (Data Extraction)**: Add Google Drive upload setup guide — `docs/data-extraction/drive-upload-setup.md` provides a step-by-step runbook for configuring OAuth-based Google Drive uploads in `ftk_extract.fsx`; documents why user OAuth credentials are required over service accounts for personal Gmail; includes troubleshooting steps and `docs/data-extraction/doserule-extraction-flowchart.md` updated to remove direct references to non-repository folders (PR #345)

* **Docs (MDR/Requirements)**: Update `software-requirements.md` to v1.1 (May 2026) — corrects stale .NET 8 reference to .NET 10; moves FHIR R4 from "Future Enhancements" to the Integration section (designed in ADR-0020); promotes MCP stdio server and NLP dose-rule extraction pipeline from "future" to implemented; expands security section to reflect ADR-0015 baseline controls (CSP, HSTS, constant-time auth, production password policy, `TypeNameHandling` fix); adds G-Standard fallback (ADR-0016) and shared clinical calculations (ADR-0019) to functional requirements

* **Docs (MDR/Validation)**: Replace placeholder validation documents — `docs/mdr/validation/integration-test-report.md` now documents the 32-test integration test suite in `Informedica.GenPRES.Server.Tests`: resource loading pipeline (error propagation, caching, reload), server command dispatch (stub-adapter command routing for 5 command types, error propagation, `requireLoaded` guard), and dose-check severity classification (Valid/Caution/Warning/Alert logic); includes coverage-gap analysis and remediation plan; `docs/mdr/validation/usability-validation-report.md` now documents the IEC 62366-1 usability validation framework with user profile (3 primary groups), 7 critical tasks with patient-safety rationale, summative test plan (≥ 10 participants, ≥ 90% success criterion), formative changes delivered to date, and pending execution status for formal validation

* **Docs**: Update ROADMAP — correct ADR count to 0000–0020 (ADR-0020 FHIR R4 EHR integration merged in PR #332) and note that the W7 FHIR/HL7 Integration design milestone is documented (PR #339)

* **Docs (MDR/Validation)**: Replace placeholder validation documents with substantive content — `docs/mdr/validation/test-strategy.md` documents the full test strategy (Expecto/FsCheck framework, 20 test projects, CI matrix across Ubuntu/Windows/macOS, unit/property/integration/security test types, coverage goals, known gaps); `docs/mdr/validation/unit-test-report.md` documents the per-module test coverage baseline (≥ 5 408 tests passing as of May 2026, including GenSOLVER canon-key/LRU/cycle-detection tests, GenFORM 131+ patient scenario tests, GenORDER pipeline scenarios, Shared BSA/eGFR/age formula tests, and JSON security regression tests)

* **Docs (MDR)**: Add ADR-0020 — `docs/mdr/design-history/0020-fhir-r4-integration.md` documents the FHIR R4 EHR integration design: stateless GenPRES/FHIR-persistent EHR architecture, bidirectional `MedicationRequest` translation (11 concrete `FhirScenario` records matching interface spec §6.1–6.11), Dutch G-Standard GPK coding (`urn:oid:2.16.840.1.113883.2.4.4.7`), Firely .NET SDK (`Hl7.Fhir.R4`) for type-safe model access, and scripts-first approach via `ImplementationPlan.fsx` / `FhirExpectoTests.fsx`; considered alternatives include HL7 v2, proprietary REST, FHIR R5, and FHIR server proxy (PR #332)
* **Docs (MDR)**: Add ADR-0019 — `docs/mdr/design-history/0019-shared-clinical-calculations.md` documents the decision to move clinical calculation modules (BSA, Age, Renal eGFR) into the Fable-compatible Shared library; covers the Fable compilation constraint, units-of-measure API design, formula catalogue (Mosteller, Du Bois, Haycock, Gehan & George, Fujimoto for BSA; CKD-EPI 2021, MDRD 4-variable, Bedside Schwartz for eGFR), and trade-offs compared to server-only and copy-on-client alternatives (PR #330)
* **Docs (MDR)**: Add ADR-0018 — `docs/mdr/design-history/0018-nlp-dose-rule-extraction.md` documents the LLM-based dose-rule extraction pipeline design; multi-stage FSX pipeline (`DoseRuleExtract.fsx`) with structured JSON output schema, provider-agnostic LLM client, human review gate, and NKF/FTK Dutch text extraction; considered alternatives include regex-only extraction and full fine-tuning (PR #329)
* **Docs (MDR)**: Add ADR-0017 — `docs/mdr/design-history/0017-lru-solver-memoisation.md` documents the W2 session-level LRU memoisation design for the constraint solver; canonical name remapping to achieve cross-patient cache sharing, `ConcurrentDictionary` thread-safety, configurable capacity/eviction policy, and considered alternatives including request-scoped and persistent caching (PR #328)
* **Docs**: Update ROADMAP current status — reflect W1 workshop completion, mark active development items (LRU memoisation, NLP extraction pipeline, G-Standard fallback, MCP server, Shared calculations), and align milestone descriptions with current implementation state (PR #327)
* **Docs (NLP)**: Improve dose-rule extraction prompt and flowchart — substantially revise `docs/data-extraction/doserule-extraction-prompt.md` with refined LLM prompting strategy, clearer field-level extraction guidance, and updated scope assumptions; update `doserule-extraction-flowchart.md` Mermaid diagram to reflect the revised extraction decision tree and align with the improved prompt (PR #321)
* **GenFORM / Client (UI)**: Add per-dose-type dose-rule checking — `Check.checkInRangeOf` now returns `bool option * string` so that empty reference or test ranges yield `None` (not applicable) instead of a spurious pass; `PrescriptionRule.fs` applies the check per individual dose type; client Formulary view adds `isAllCaution` check rendering a blue MUI `Alert` (severity "info") when every dose-check entry is `Caution`; `GenPres.fs` colour-codes menu items with a light-blue tint (`#e5f6fd`) for Caution-only results; `DoseCheckColor.fsx` prototype extended with V2 "no monitoring" handling (PR #319)
* **Scripts (NLP)**: Overhaul dose-rule extraction pipeline — replace `DoseRuleExtraction.fsx` with a comprehensive `DoseRuleExtract.fsx` (1 952 lines); add `DoseRuleExtractInteractiveDemo.fsx` (261 lines) for step-by-step exploration of the extraction workflow; significantly expand and restructure `docs/data-extraction/doserule-extraction-prompt.md` with improved LLM prompting strategy, structured JSON output schema, and field-level extraction guidance; update `DoseRuleTests.fsx` and `DoseRuleValidation.fsx` with revised test cases and validation logic (PR #317)
* **Scripts (GenFORM)**: Add `GStandDoseRules.fsx` — prototype for G-Standard adult dose-rule fallback; detects medications that have no adult entry in the GenFORM spreadsheet and supplements them with data from the `ZForm.GStand.createDoseRules` pipeline; guards against continuous-dosing and reconstitution-only products; annotates synthetic rules with `Source = "G-Standaard"`; issue #307 (PR #310)
* **Docs (MDR)**: Add ADR-0016 — `docs/mdr/design-history/0016-gstand-dose-rule-fallback.md` documents the G-Standard dose-rule fallback design: type-hierarchy mismatch between `ZForm.DoseRule` and `GenFORM.DoseRule`, Source provenance annotation, adult threshold (age ≥ 18 yr or weight ≥ 40 kg), continuous-dosing filter, reconstitution guard, and considered alternatives (PR #313)
* **Client (UI)**: Add color coding for G-Standard dose rule check — `TextBlock` severity levels (Valid/Caution/Warning/Alert) rendered with distinct colours in the Formulary view; `DoseCheckColor.fsx` server-side prototype and migration guide added; server `applyDoseCheck` updated to emit structured severity alongside the check result (PR #309)
* **Shared (Calculations)**: Implement `Calculations.fs` — port all clinical calculation modules to the Shared library (Fable-compatible); `BSA` module with Mosteller, Du Bois, Haycock, Gehan & George, and Fujimoto formulas; `Age` module with post-menstrual age, adjusted (corrected) age, and chronological age in days; renal module with CKD-EPI Creatinine 2021, CKD-EPI 2009, MDRD 4-variable, and Bedside Schwartz eGFR formulas plus KDIGO 2012 GFR classification; all public APIs use F# units of measure (`int<gram>`, `int<cm>`, `float<bsa>`, `float<mL/minute/normalM2>`) for compile-time type safety with zero runtime overhead in JavaScript (PR #301)
* **Docs (MDR)**: Add GenSOLVER stability analysis and risk management documentation — `docs/domain/gensolver-stability-analysis.md` maps the three problems identified by Đelić (2022) onto the current implementation (efficiency fixed, incorrect-increment arithmetic fixed, cycle stability partially mitigated via `MAX_CALC_COUNT` cap); `docs/mdr/risk-analysis/` adds structured hazard analysis, risk control table, and risk management plan/report; `docs/discrepancies-analysis.md` documents known solver limitations and open stability questions (PR #303)
* **Client (UI)**: Add login/logout icons to title bar — `Login` icon displayed when logged out, `Logout` icon displayed when authenticated; button left margin added for improved spacing (PR #292)
* **Client (UI)**: Add admin authentication and log analysis — login/logout flow with password-based token auth; Settings page gated behind authentication; list and analyze server log files; `GENPRES_RELOAD_PASSWORD` env var renamed to `GENPRES_PASSWORD`; `SideMenu` items support disabled state for future access control (PR #288)
* **Scripts (Shared)**: Add `RenalCalculations.fsx` — Fable-compatible eGFR prototype for the Shared library; CKD-EPI Creatinine 2021 (no race coefficient), CKD-EPI 2009, MDRD 4-variable, and Bedside Schwartz (paediatric) formulas; creatinine (mg/dL ↔ µmol/L) and urea/BUN (mg/dL ↔ mmol/L) unit conversions; KDIGO 2012 classification (`Normal` → `KidneyFailure`); 31 Expecto tests (PR #284)
* **Scripts (GenSOLVER)**: Add `LoopDetect.fsx` — state-fingerprint-based cycle detection and bound-width convergence monitoring; wraps the solver inner loop with `StateFingerprint` (FNV-1a hash), `CycleDetector`, `ConvergenceTracker`, and `DetectingLoop.solve` returning a typed `TerminationReason` (`HardLimit` / `CycleDetected` / `PotentialStall`); 9 Expecto tests included (PR #249)
* **Server (MCP)**: Add `Informedica.MCP.Server` — new executable project wiring GenFORM and GenORDER APIs into a Model Context Protocol (stdio) server; implements `McpTools.GenForm.fs` handler, registers tools via `McpServerBuilder`, and adds `ModelContextProtocol` + `Microsoft.Extensions.Hosting` NuGet dependencies (PR #250)
* **Client (UI)**: Add remember filter functionality — introduces `EmergencyListFilter` and `ContinuousMedsFilter` state fields with controlled `selectedFilter`/`onFilterChange` props on `ResponsiveTable`; filter state persists across re-renders in Emergency List and Continuous Medications views (PR #251)
* **Client (UI)**: Add templating fields for emergency list — facilitates switching to prescribe mode for an emergency medication; adds template fields (`TemplateGeneric`, `TemplateRoute`, `TemplateDoseType`, `TemplateIndication`) to shared models and wires through server API and client app (PR #243)
* **GenFORM**: Resolve `min adj to max` constraints for patient — `PrescriptionRule.fs` now handles the adjustment of minimum doses relative to maximum constraints; 131 new test cases added to `Informedica.GenFORM.Tests` (PR #243)
* **Docs**: Add ADR for template-based prescribing — new design decision document describing the emergency medication prescribing template approach (PR #245)
* **Build/CI**: Add comprehensive Copilot instructions and prompt files — `.github/copilot-instructions.md` updated with full project guidance; four reusable prompt files added for `add-dose-rule`, `fix-failing-test`, `new-fsx-script`, and `review-pr` workflows (PR #247)
* **Client (UI)**: Localise hardcoded UI strings — replaces hardcoded Dutch strings across client views with localised terms; adds new `Terms` DU cases for shared, patient, nutrition, and interaction labels; language selector now shows short language code instead of flag emoji (PR #239)
* **Scripts (GenSOLVER)**: Add `LRUSolverIntegration.fsx` — W2 final step; session-level `SessionSolver` that integrates the LRU cache into the constraint solver with canonical name-remapping, 6 correctness tests, and a 50-patient capacity benchmark (PR #238)
* **Client (UI)**: Improve overall layout — responsive table rendering, sidebar initialisation, conditional totals bar, and layout design documentation update (PR #235)
* **Scripts (GenSOLVER)**: Add `CanonKeyInvariant.fsx` — 8 unit tests + 6 FsCheck property tests for `CanonKey`; validates key normalisation, round-trip symmetry, and hash-stability invariants (PR #233)
* **Scripts (GenSOLVER)**: Add `LRUCache.fsx` — session-level LRU cache prototype for the constraint solver; implements `LRUCache<'K,'V>` (thread-safe, O(1) get/put/evict, configurable capacity), `Solver.solveAllLRU` with canonical keys for cross-variable-name sharing, and Expecto correctness tests plus a 10-patient dosing benchmark (PR #220/221)
* **Tests (GenSOLVER)**: Add `LRUCacheProps.fsx` — FsCheck property-based tests for the `LRUCache` module; validates cache invariants (capacity, eviction, thread-safety), get/put correctness, and stress-test properties (PR #230)
* **Scripts (FHIR)**: Add `ImplementationPlan.fsx` — comprehensive FHIR R4 integration prototype: defines `FhirScenario` and `FhirMedicationRequest` types, implements bidirectional translation (`toFhirMedicationRequest` / `fromFhirMedicationRequest`), maps scenarios 6.1–6.6 from the interface specification, and documents the path to full `Hl7.Fhir.R4` integration (PR #215)
* **Client (UI)**: Improve interactions feature — deduplicate drug-interaction requests, fix `retryDrugNames` `InProgress` state handling, resolve unbounded concurrency (PR #216)
* **Scripts (FHIR)**: Add `FhirExpectoTests.fsx` — Expecto test scaffolding for the six FHIR translation scenarios; covers `toFhirMedicationRequest` output shape, `fromFhirMedicationRequest` round-trip, and Dutch G-Standard coding system constants
* **Server**: Graceful shutdown support — server now cleanly terminates active agents and connections on SIGTERM/SIGINT
* **Server**: Switch to bounded domain modular architecture — server modules reorganised as independent bounded contexts for improved cohesion and testability; legacy code removed
* **Server (Agents)**: Add `Agent.createReplyAsync` — new variant that accepts `'Request -> Async<'Reply>` to avoid blocking thread-pool threads in async agent workflows
* **Client (UI)**: Update to latest Fable releases (Feliz.Router patched for compatibility)
* **Tests (GenFORM)**: Migrate test scaffolding into formal CI test suite — 218 lines of new Expecto tests
* **Tests (GenORDER)**: Migrate test scaffolding into formal CI test suite — 120 lines of new Expecto tests
* **Build**: Add Fantomas pre-commit hook — F# source files are now auto-formatted on every commit; `.fantomasignore` updated to exclude client UI code
* **Docs**: Add ADR-0015 security baseline — new design-history document defining the server-side and client-side security threat model, remediation status for the demo deployment, and deferred items; updated with XFF bypass and Content-Security-Policy details (PR #298)

### Changed

* **Build (deps)**: Bump `FSharp.Data` from 8.1.2 to 8.1.10 in `scripts/load-dependencies.fsx` (PR #345)

* **Build (deps)**: Upgrade to Fable 5 stable — bump `Fable.Core` from `5.0.0-rc.2` to `5.0.0` stable, `Fable.Elmish.React` to `5.6.0`, and `Fable.Elmish.HMR` to `9.0.0`; update `dotnet-tools.json` to matching Fable CLI version (PR #323)
* **Build (deps)**: Update client packages — bump Vite to `8.0.9`, `@vitejs/plugin-react` to `6.0.1`, React to `19.2.5`, `@mui/material` / `@mui/icons-material` / `@mui/x-data-grid` to latest 9.x, and associated peer dependencies; `react-markdown` to `10.1.0` (PR #324)
* **Build (deps)**: Bump `Fable.Remoting.Giraffe` 5.24 → 6.1, `Fable.Remoting.Server` 5.42 → 6.1, `Fable.Remoting.Client` 7.35 → 8.0 (transitively `Fable.Remoting.Json` 2.25 → 3.0, `Fable.Remoting.MsgPack` 1.25 → 2.0), and drop the `Giraffe = 6.4.0` pin in `paket.dependencies`. Paket re-resolves `Giraffe` to 8.2 (required by `Fable.Remoting.Giraffe 6.1`) and keeps `Saturn 0.17`. The original L1 binary mismatch against Giraffe 7+ on .NET 10 (documented in `docs/security/2026-04-10-security-review.md`) is fixed upstream; the `safeWebApi` wrapper in `Server.fs` is retained as defense-in-depth with a refreshed comment.
* **Build (deps)**: Bump `FsToolkit.ErrorHandling` from 5.1.0 to 5.2.0 (PR #306)
* **Codebase**: F# 8 syntax modernisation and cleanup — adopt shorthand lambdas (`_.Property`) and modern indexer syntax (`items[0]`); remove unused `open` statements and NuGet package references across multiple modules; refactor `createComponents` in `Medication.fs` to drop unused `solutionRule` parameter; update string-interpolation formatting to use explicit format specifiers throughout (PR #305)
* **Docs**: Update security documentation — security review document revised, X-Powered-By disclosure deferred, unused NuGet package removed (PR #299)
* **Client (UI)**: Migrate MUI from v7 to v9 — replace deprecated props (`color`, `display`, `alignItems`, `PaperProps`) with `sx` and `slotProps` APIs across all client components; chips rendered inline with `Chip` component; centralise style definitions in `Totals` and `Typography` modules (PR #289)
* **Client (UI)**: Extract JSX inline anonymous records — refactor Fable JSX `sx` props from inline anonymous records to named `let` bindings per F# coding guidelines; fix Markdown linting errors in docs (PR #290)
* **Client (UI)**: Extract inlined JSX event handler lambdas — `onChange` and `onClick` handlers in `Patient.fs`, `Prescribe.fs`, and `Settings.fs` extracted to named `let` bindings per F# coding guidelines; guidelines updated to explicitly require extraction of non-trivial event handlers from JSX (PR #293)
* **Docs**: Update shell script documentation — headings revised and sections expanded to cover helper scripts, pre-commit formatting, Docker usage, and local development tool invocations (PRs #295, #296)
* **GenSOLVER**: Prevent value explosion — cap cartesian-product size at `MAX_CALC_COUNT` (500) in `ValueRange.calc`; solver falls back to min/max bounds instead of full product when threshold exceeded, eliminating `ValueSetOverflow` errors; document all solver/pipeline safeguards in ADR-0014 (PR #285)
* **GenORDER / GenSOLVER**: Staged value expansion for timed orders — two-phase expansion via `skipRate` parameter: dose-quantity variables expand first, rate variables expand only after dose quantity is pinned, preventing combinatorial explosion in `OnceTimed`/`Timed` orders (PRs #283, #285, #286)
* **GenFORM / GenORDER (Order)**: Improve component dose display — all `wrap` calls now include both base dose fields and their adjustment counterparts (`QuantityAdjust`, `RateAdjust`, `PerTimeAdjust`) in alert/caution outputs; `DoseRule.useAdjust` now checks substance, component, and form levels; single-component medications use the component dose as the orderable dose when no orderable-level dose is set (PR #253)
* **Docs**: Restructure `docs/mdr/design-history/` as numbered ADRs with consistent naming — all design-history documents renamed with `0001`–`0013` prefixes for discoverability and traceability (PR #245)
* **Docs (MCP)**: Update MCP server architecture document — fix file structure listing and pin `ModelContextProtocol` to version `1.2.0` (PR #241)
* **Client**: Refactor environment variable access to use `AppEnv` module — adds `asEnv` Fable-compatible helper (`unbox<'T>`), eliminating scattered inline environment reads; fixes `appendScenarioToTreatmentPlan` naming to remove shadowing of outer `updateTreatmentPlan`; prevents concurrent duplicate `UpdateOrderPlan` requests by checking `InProgress`/`Recalculating` state (PR #223)
* **Docs**: Update `0007-clean-safe-architecture.md` to reflect implemented safe-and-clean architecture state and add code-verified implementation notes (PR #227)

### Fixed

* **Docs (MDR)**: Fix document inaccuracies raised in PR reviews — correct six factual errors identified by automated reviewers across ADR-0017, ADR-0019, ADR-0020, and the unit-test report: ADR-0017 corrects the canonical-key property count; ADR-0019 uses accurate module and function names matching the implementation; ADR-0020 fixes the `DoseType` invariant description and corrects the IHE URL; unit-test-report fixes a section heading and removes a stale reference to `pickNearestHigherElseLower` (PR #337)
* **GenFORM**: Improve solution rule printing — fix multi-substance ambiguity in parenteralia printing, revert an incorrect percentage-printing change, and guard against divide-by-zero errors in solution rule display; `SolutionRule.fs` refactored for cleaner print formatting (PR #325)
* **Server**: Close mid-stream silent-swallow gap in `safeWebApi` — the exception handler now logs the ABI fault unconditionally (stderr + structured logger when `GENPRES_LOG` is set) even after `Response.HasStarted`, so mid-stream exceptions no longer disappear silently; status-code rewrite is still skipped when the response has started (cannot rewrite headers) but the caller at least gets a log entry
* **Client (UI)**: Fix token-based auth replacing plaintext password storage — logout now properly clears token and authentication state; concurrent admin requests guarded by `InProgress` state (PR #288)
* **GenFORM**: Fix `OnceTimed` dose rule validation — updated to accept `MaxRate` or `MaxRateAdj` as valid conditions alongside `MaxTime`/`TimeUnit`; missing-field check now requires at least one of these three options (PR #255)
* **GenORDER**: Fix empty `ValueUnit` collection — `toValueUnit` returns `None` when the result is empty, preventing creation of invalid value units (PR #255)
* **GenFORM / Build**: Fix build failure caused by incompatible message error types (PR #243)
* **Client (UI)**: Remove hardcoded year ("2023") from application title bar (PR #238)
* **Client (UI)**: Fix layout overflow — replace `React.Fragment` with `Box` for correct overflow containment in universal layout; conditional totals bar rendering and duplicate padding corrections (PR #229, PR #235)
* **Client (UI)**: Remove hardcoded year from app title — '2023' removed from `GenPres.fs`; title now reads 'GenPRES \<page\>' without a stale year (PR #237)
* **Client (UI)**: Replace confusing language flag emoji with short language code in title bar language selector (PR #239)
* **Client (UI)**: Improve interactions management — InProgress guard prevents redundant server calls when a request is already in flight; unused `drugs` variable removed (PR #224)
* **Scripts (FHIR)**: Fix `ImplementationPlan.fsx` — major rework with correct FHIR property mappings and a full end-to-end round trip from a calculated `GenOrder.Order` to `FhirMedicationRequest` and back (PR #222)
* **Client (UI)**: Fix "Select All" in treatment plan table — rows now correctly toggle; unfiltered row search replaced with filtered-row lookup for O(n²) → O(n) improvement (PR #217)
* **Build**: Exclude `.fsx` scripts from Fantomas automatic formatting (PR #218)
* **Build**: Fix Fantomas glob pattern — scripts directory path corrected so `.fsx` files are properly ignored (PR #219)
* **Build**: Bump `yaml` dependency in client project (PR #225)
* **Build**: Bump `picomatch` from 4.0.3 to 4.0.4 in client project

### Security

* **Server**: Fix XFF bypass on rate limiter — `X-Forwarded-For` header spoofing closed; server now correctly identifies client IP through all proxy hops when determining rate-limit buckets (PR #298)
* **Server / Client (UI)**: Fix security headers — Content-Security-Policy, HSTS, `X-Content-Type-Options`, and `Referrer-Policy` headers tightened; demo deployment gaps L1/L2/B2/A2/D2 closed (PR #298)
* **Server (Json)**: Disable Newtonsoft.Json `TypeNameHandling.Auto` — flip the default in `Informedica.Utils.Lib/Json.fs` to `TypeNameHandling.None` to eliminate the latent gadget-chain RCE foot-gun if any future caller passes attacker-controlled JSON to `deSerialize`. The setting is currently unreachable from the network (Fable.Remoting uses its own binary serialization) but the dangerous default is invisible to grep and would silently weaponise the next contributor who calls `Json.deSerialize` on untrusted input. Three Expecto regression tests added under a new `JsonSecurity` sub-module guard the default — they fail loudly if the setting is ever reverted. Verified by the full server test suite (5408 passed). Resolves §7.1 C1 of the [2026-04-10 security review](docs/security/2026-04-10-security-review.md)
* **Server (auth)**: Constant-time password comparison on `ReloadResources` — replace plain `<>` string equality in `ServerApi.Services.fs` with `CryptographicOperations.FixedTimeEquals` on UTF-8 bytes. The fail-closed default (no `GENPRES_PASSWORD` env var = always reject) is preserved. The deeper structural fix — migrating `ReloadResources` onto the HMAC token system used by `LogAnalyzerCmd` so the raw password no longer travels on the wire — is tracked by an inline `TODO(D4 follow-up)` comment. Resolves §7.1 D4
* **Server (startup)**: Production password policy enforcement — new `validateProductionPassword` in `Server.fs` runs before any HTTP listener is bound and refuses to start when `GENPRES_PROD=1` and `GENPRES_PASSWORD` is missing, empty, whitespace-only, or shorter than 16 characters. Demo mode (`GENPRES_PROD≠1`) is unaffected. The policy is documented in `.env.example` and in a new "Password policy" subsection of `DEVELOPMENT.md`. Resolves §7.1 E2
* **Build (Docker)**: Stop baking `GENPRES_URL_ID` into the published image — remove `ARG GENPRES_URL_ARG` / `ENV GENPRES_URL_ID=$GENPRES_URL_ARG` from `Dockerfile` so the proprietary Google Sheet ID is no longer visible to anyone with `docker inspect` access. Replaced with empty `ENV GENPRES_URL_ID=` / `ENV GENPRES_PASSWORD=` defaults so the variables remain discoverable by container management UIs (Plesk, Portainer, Rancher, Kubernetes manifests) while operators inject the real values at container runtime via `docker run -e`, Docker secret, or Kubernetes secret. All five docs that referenced the old `--build-arg GENPRES_URL_ARG` pattern updated (`README.md`, `AGENTS.md`, `.github/copilot-instructions.md`, `docs/mdr/design-history/0001-system-architecture.md`, `DEVELOPMENT.md`). Sheet ID rotation completed 2026-04-10 (operator-confirmed). Resolves §7.1 E3
* **Server (logging)**: Redact `GENPRES_URL_ID` in startup banner — previously printed the full Sheet ID, leaking the proprietary value into anywhere logs were shipped, screenshotted, or pasted into a bug report. The banner now masks the ID to its last-5 characters prefixed with `***` (e.g. `***j8SS8`) — enough fingerprint for an operator to confirm the right ID is loaded, without exposing the secret. Existing `***`/`NOT SET` masking for `GENPRES_PASSWORD` preserved
* **Server (config)**: Treat empty / whitespace-only env vars as unset — the new empty `ENV` defaults in `Dockerfile` would otherwise come back from `Env.getItem` as `Some ""` (because `Env.getItem` only treats `null` as `None`), bypassing the existing `failwith "No GENPRES_URL_ID"` and the `validateProductionPassword` `None` branch. Four call sites in `Server.fs` (`provider`, `validateProductionPassword`, banner `password`, banner `urlId`) now pipe through `Option.filter (System.String.IsNullOrWhiteSpace >> not)` so an empty value is reported as not-set rather than misinterpreted as a real value
* **Docs (security)**: Add comprehensive security review at `docs/security/2026-04-10-security-review.md` — long-form (~6500-word) three-deployment-context analysis (dev / on-prem / SaaS) covering authentication, server hardening, deserialisation, client, secrets/supply chain, audit/MDR, and external integrations. 32 findings with file:line evidence, code excerpts, MDR / 21 CFR Part 11 mapping, three-bucket remediation roadmap, and a post-implementation status section tracking the §7.1 "Do now" items resolved in this changelog entry

---

## [0.1.2-alpha.1] - 2026-03-23

> ⚠️ **Alpha release** — Early development stage. Major features are incomplete. **Not for clinical use.**

### Added

* **Architecture**: Modular agent bounded contexts — safe and clean architecture with Command/Response pattern for ZForm, ZIndex, GenForm, and GenOrder agents (PR #204)
* **Server**: Graceful shutdown support with proper resource cleanup (PR #207)
* **Build**: Enforce Fantomas code formatting on all projects at commit time (PR #208, #209)
* **Tests**: Add formal Expecto tests for GenForm, GenOrder, and NKF libraries (PR #206)
* **Tests (Agents)**: Convert `Agents.Lib` tests to Expecto.Flip reversed-argument style (Issue #197)
* **Docs**: Additional F# documentation and implementation proposals (PR #201)
* **Scripts**: `GenCORECalculationsScaffolding.fsx` for W3 GenCORE test scaffolding — catalogues pure functions in Calculations and Measures modules and generates Expecto test scaffolding
* **Scripts**: `GenCOREPatientScaffolding.fsx` for W3 GenCORE patient scaffolding — identifies coverage gaps and provides concrete test scaffolding for Patient modules
* **Scripts**: `GenFORMTestScaffolding.fsx` for W3 GenFORM test scaffolding — catalogues pure functions and generates scaffolded Expecto tests for the GenFORM library
* **Scripts**: `GenOrderTestScaffolding.fsx` for W3 GenORDER test scaffolding — identifies coverage gaps and provides concrete test scaffolding for Patient, Medication, and OrderVariable modules
* **Server/GenForm**: Improve error handling when resources (Google Sheets / CSV) cannot be loaded
* **Scripts**: `NKFTestAnalysis.fsx` for W3 NKF test coverage — catalogues 14 pure testable functions and prints ready-to-use Expecto test cases
* **Tests (ZForm)**: Migrate 11 pure ZForm tests from `ZFormCITests.fsx` script into `tests/Informedica.ZForm.Tests/Tests.fs` formal test suite (W3)
* **Scripts (NKF)**: Add `NKFCITests.fsx` — 19 pure NKF tests ready for CI migration (W3)
* **Scripts (NKF)**: Add `NKFTestAnalysis.fsx` — W3 test coverage analysis for NKF library
* **Scripts (ZForm)**: Add `ZFormTestMigration.fsx` — analysis script for ZForm test migration
* **Scripts**: Add `TestMigrationStatus.fsx` — W3 test migration status across all libraries
* **Scripts (ZForm)**: Add `ZFormCITests.fsx` — 11 pure ZForm tests ready for CI migration (W3)

### Changed

* **Build**: Apply Fantomas formatting to all F# source files (formatting-only change, no logic changes)
* **Docs**: Update F# code formatting instructions to reflect Fantomas configuration

### Removed

* **Scripts**: Remove W3 analysis scripts (`GenCORECalculationsScaffolding.fsx`, `GenCOREPatientScaffolding.fsx`, `GenFORMTestScaffolding.fsx`, `GenOrderTestScaffolding.fsx`, `NKFCITests.fsx`, `NKFTestAnalysis.fsx`, `TestMigrationStatus.fsx`) — content has been migrated to formal CI test suites

### Fixed

* **Server (Agents)**: Convert `processOrderPlanCommand` and `processNutritionCommand` to use `let!` for async calls instead of `Async.RunSynchronously`, preventing thread-pool starvation
* **Dependencies**: Update Fable to latest version (PR #205)
* **Build**: Apply Fantomas formatting to client UI code (PR #209)
* **Build**: Apply Fantomas formatting to all F# source files (formatting-only change, no logic changes)
* **Docs**: Update F# code formatting instructions to reflect Fantomas configuration

### Removed

* **Scripts**: Remove W3 analysis scripts (`GenCORECalculationsScaffolding.fsx`, `GenCOREPatientScaffolding.fsx`, `GenFORMTestScaffolding.fsx`, `GenOrderTestScaffolding.fsx`, `NKFCITests.fsx`, `NKFTestAnalysis.fsx`, `TestMigrationStatus.fsx`) — content has been migrated to formal CI test suites

### Fixed

* **Server/GenForm**: Improve error handling when resources (Google Sheets / CSV) cannot be loaded
* **Server (Agents)**: Convert `processOrderPlanCommand` and `processNutritionCommand` to use `let!` for async calls instead of `Async.RunSynchronously`, preventing thread-pool starvation
* **Tests**: Fix errors in test scaffolding scripts (PR #203)
* **GenOrder**: Fix incompatible substance concentrations causing incorrect product filtering
* **GenOrder**: Add warning when filtering out products with incompatible units
* **Client (UI)**: Fix date formatting — zero-padded day/month display (e.g., `01 - 03 - 2026`)
* **Docs**: Fix 3 code-snippet bugs in `docs/mdr/design-history/0008-agent-architecture.md`

---

## [0.1.1-alpha] - 2026-03-16

> ⚠️ **Alpha release** — Early development stage. Major features are incomplete. **Not for clinical use.**

### Added

* **Client (UI)**: Move resource-reload action to the Settings page for better UX organisation
* **Client (UI)**: Improved loading and calculation busy-state indicators
* **Scripts (GenSolver)**: Add `Benchmark.fsx` — baseline performance measurements for constraint solver (Roadmap W2)
* **Scripts (GenSolver)**: Add `Profile.fsx` — profiling script for W2 review
* **Scripts (GenSolver)**: Add `Memo.fsx` — prototype memoization layer for `Equation.solve` (Roadmap W2)
* **Scripts (GenSolver)**: Add `CoverageAnalysis.fsx` — W3 test-coverage analysis
* **Scripts (GenForm)**: Add `LocalProducts.fsx` — prototype for type-safe local product support (`ProductId = ZIndex | Local`)
* **Docs**: Expanded user guide with examples table and deployment URLs
* **Tests (ZIndex)**: Port ZIndex test script to the formal test suite

### Fixed

* **Client (UI)**: Fix proper loading mask when reloading resources
* **Client (UI)**: Remove duplicate is-loading logic; clear error banner when server returns online
* **Server**: Improve error handling and propagation when resources cannot be loaded
* **Server**: Fix errors in profile and benchmark scripts
* **ZIndex Tests**: Prevent data loss of pre-existing BST files in fixture teardown
* **Docs**: Fix Markdown lint warnings in user guide

---

## [0.1.0-alpha] - 2026-03-11

> ⚠️ **Alpha release** — Early development stage. Major features are incomplete. **Not for clinical use.**

### Added

* **Client**: Add total dose adjust and rate schedule time display
* **Client**: Add navigation to orderable dose quantity
* **Client**: Even distribution of totals in bottom view
* **Server**: Allow multiple nutrition scenarios
* **Server**: Implement multiple order context filter settings for nutrition
* **Client (TPN)**: First working version of rendering a nutrition (TPN) order in the UI
* **Client (TPN)**: Render min/max values when there is a navigation option for a variable
* **Client**: Counting button with support for repeated clicks or holding the button
* **Server**: Implement navigation and processing of TPN orders
* **Server**: Improved variable value rendering — now prints min/max cases alongside main value
* **GenOrder**: Pick nearest higher (else lower) component quantity when component orderable quantity is set
* **GitHub**: PR sub-template for documentation and non-code changes
* **GenForm**: New formulary product type defined (implementation pending)
* **GenForm**: Better support for different types of formulary products and additional substances
* **Server**: New command type for nutrition

### Changed

* **Client**: Set UI to 80% zoom level for better screen fit
* **Client**: Use theme to size UI for desktop and mobile
* **Client**: Rename "intake" to "totals" in nutrition view
* **Client**: Move zoom level to document index
* **Client**: Give bottom view a light background color
* **Docs**: Prototype TypesSplit.fsx for ValueUnit type reorganisation (GenUnits)
* **Client**: Centralize shared models — remove and consolidate duplicated code into shared models
* **Client**: Rename message cases and simplify duplicated UI logic for cleaner code
* **Client**: Shared patient business logic centralised between client and server
* **GenOrder**: Improved printing of component quantity
* **GenOrder**: Print dose adjust only when it has defined constraints; otherwise show dose per time (or dose adjust per time)
* **AGENTS.md / CLAUDE.md / CONTRIBUTING.md**: Stricter rules for AI/LLM use — script-only policy clarified and expanded
* **AGENTS.md**: Clarified module shadowing pattern documentation for FSI script-based development
* **GenForm**: Pretty print invalid dose rule data to console for improved debugging
* **Utils**: Improved web download with `Result` type for explicit error handling and propagation
* **Dependencies**: Bump `immutable` npm package to 5.1.5
* **Dependencies**: Update NuGet transitive dependencies; pin `Microsoft.Net.Test.Sdk` to 18.3.0
* **Docs**: Improve FSI MCP server usage instructions, including auto-load Claude file guidance

### Removed

* **Client**: Remove non-functioning clear buttons
* Outdated FSI script files updated to match latest source code signatures
* Unused `.fs` source files removed from repository

### Fixed

* **Client**: Fix missing autocomplete label rendering due to Fable string interpolation issue
* **GenOrder**: Fix silent swallowing of error in fetch equations
* **Client (TPN)**: Fix Substance key mismatch — phosphate and vitamin D data was never rendered
* **Client**: Add type annotation to prevent compiler warning
* Fix npm build warnings caused by conflicting glob package versions (Mocha compatibility)
* Update all FSI script files to latest source code signatures
* Proper error handling and propagation for Google Sheet data retrieval
* Remove all hard-coded Google Sheet URL ID references from source files
* **GenForm**: Prevent comparing incompatible value units in product filtering
* **GenForm**: Fix race condition using a non-concurrent collection in an async context

---

## About This Changelog

### For Contributors

When contributing, please ensure:

* All tests pass
* Documentation is updated
* CHANGELOG.md is updated (add to [Unreleased] section)
* Follow [conventional commit messages](.github/instructions/commit-message.instructions.md)
* Consider MDR impact for safety-related changes

### Versioning

This project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html):

* **Major (x.0.0)**: Breaking changes, major features, architectural changes
* **Minor (2.x.0)**: New features, non-breaking enhancements
* **Patch (2.0.x)**: Bug fixes, security patches, minor improvements

### Release Types

* **Alpha**: Early development, major features incomplete, not for clinical use
* **Beta**: Feature-complete, undergoing validation, limited clinical testing
* **Release Candidate (RC)**: Validation complete, final testing before release
* **Stable**: Production-ready, clinically validated, regulatory compliance

### Design decisions

This CHANGELOG.md is the user-facing release notes. Architecture decisions are recorded in [`docs/adr/`](docs/adr/) and the history of every change is in `git log`; the regulatory design history file is maintained in the separate, proprietary MDR documentation repository.
