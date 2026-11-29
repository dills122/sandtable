using System.Security.Cryptography;
using System.Text;
using Cna.Core.Actions;
using Cna.Core.Exercises;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Representative canonical command/receipt hashes measured on merged S6b for
// each supported builder/retained-role pair. Terminal stream hashes pin the
// complete selected histories; exact prefix addresses pick the golden cut.
internal static class HostBuilderRoleGoldens
{
    private static readonly Dictionary<string, string> Histories = new(StringComparer.Ordinal)
    {
        ["campaign-native-combat-infantry/12345/land.position.end-of-turn/checkpoint"] = "fd8d1ff0eb74d950f1af5488283a4b61d8ba9e4277c557c6a257413a78b13abc",
        ["campaign-native-combat-infantry/12345/land.position.operation-1.second-player.movement-and-combat.reserve-release/s7c-second-unpayable"] = "06d26b064c0e942b329dccd056a7027c22e4215276711b66aa2532b309a93a27",
        ["campaign-native-combat-infantry/12345/land.position.operation-2.initiative-declaration/s7c-second-selection-timeout"] = "a9450a41b10ec8c730a69a5a474cf9be7e592af29c93eabe4160d49dbc07eb03",
        ["campaign-native-combat-ten-toe/12345/land.position.end-of-turn/checkpoint"] = "38250e65b3af9a756ec011b2cfe00611c48fee52fd102cfbe89625ab109a77cf",
        ["campaign-native-combat-ten-toe/12345/land.position.operation-2.initiative-declaration/s7c-second-payable"] = "2ed9ad3f9a7353ee80ba77ae3372a2b3288c0d8d378b1e40011a3866145af99b",
        ["campaign-native-combat-ten-toe/12345/land.position.operation-3.second-player.reserve-designation/checkpoint"] = "253eb5f468324b4b4d8e0864e52cb8f1c5f3024803464df4de66dcaed044f9be",
        ["campaign-native-combat-ten-toe/5/land.position.operation-2.initiative-declaration/s7c-second-custody"] = "de4132e05230417db1443f0e84953d835d5984fd3391d9ea5619484ba42ff262",
        ["campaign-native-combat-ten-toe/5/land.position.operation-2.second-player.reserve-designation/checkpoint"] = "8cf1a58cfff72fe82c93568a33166eefbc9f1c6c8660365183089dcfd0597e62",
        ["campaign-native-combat-ten-toe/5/land.position.operation-3.initiative-declaration/checkpoint"] = "9d53a339454eef306367c00330cd6406748b5932d3da9f93503daffcc920ab18",
        ["campaign-native-combat-ten-toe/6/land.position.operation-2.initiative-declaration/s7c-second-retreat"] = "ce17c32caaef5f894445d75468fa01f5a70c1bb24052e287f702e03de23e8802",
        ["campaign-native-combat-ten-toe/66/land.position.operation-2.second-player.reserve-designation/checkpoint"] = "eaa425f8f7d0e69648a7a31d3b14ca777744c45d3dd7a77e744a3495ca7b030d",
        ["campaign-native-combat-ten-toe/83/land.position.operation-3.second-player.reserve-designation/checkpoint"] = "75582d8c5d3a9a177448b06c5a2b95ae14058ce2624a469016e6b921491aa5fe",
        ["campaign-native-combat-triple/12345/land.position.operation-2.initiative-declaration/s7c-second-release-cycle-timeouts"] = "476fc1dac0da7fcd7c9a5b6f8c4580653042dac0ac8b4fe66576f9dfe2fde628",
        ["campaign-s3-nonlegacy-repeat/66/land.position.operation-2.first-player.movement-and-combat.movement/checkpoint"] = "5c09d249f1c92ceb9a85a38eb6e388cf168653f98491720d1b0503eef8a509ed",
        ["campaign-s3-nonlegacy-repeat/66/land.position.operation-3.initiative-declaration/s7c-later-second-release"] = "2d078be734783f09697697f616ee0c3cf74bf1f7fa1d57a652f333e4287a2701",
        ["campaign-s3-nonlegacy-repeat/83/land.position.end-of-turn/s7c-later-second-release"] = "b539bcb2bac440eef0efd6a333d3b34b160660da1ac5b48d361b900e43a8d3a7",
        ["campaign-s3-nonlegacy-repeat/83/land.position.operation-3.first-player.movement-and-combat.movement/checkpoint"] = "4f26849839db6f7100c4bcc428321f786a67d4b83378858ad5fac2d874432203",
    };

    private static readonly Dictionary<string, (string Command, string Receipt)> Commands = new(StringComparer.Ordinal)
    {
        // 1: native-combat-anti-armor
        ["617bcd651c19ba82bcc692c63de561656570603e8e9da4e627efc58da49e82e6/native-combat-anti-armor"] = ("b24734599ad50cce83090df627780b73b33a519410a4d5b4712605924cfb5174", "20f445cfc018bb325be8506c52461f2f42ba0a8db385a74ca0fb4062311f142d"),
        // 1: native-combat-assault-result
        ["98a729a751039998744526f8ec750d4f367759c660c2147254981728c75f94f7/native-combat-assault-result"] = ("d276b2f9eb2ab4ea2abbc326f2f1b5313ac06171d87f7d76c146bda17a4b4d56", "8711da7ee6713d979648cdac685d5d54626793394c59fec8c3cb0cb3e29f2f83"),
        // 1: native-combat-barrage
        ["8357a517aa150183d4a22f520b95a8bd945f93215719578c42cf46c4cec0d4ed/native-combat-barrage"] = ("b830761c61980eb4cafcea4d2c43219df2f7408dab401cee47bb00fafddd5357", "abc925a392b872b3d417cc77d89eb1a0644050bef5a84bce6ea4b94fe2748df1"),
        // 1: native-combat-cancelled-assault
        ["5c4dfb31f827207e5a869f19cf1f73802a49e33609fa015e486d34ca4d0bdc20/native-combat-cancelled-assault"] = ("75a15101fee2a17cf3506068ff4c0deeb3770691c5c8d02aa24c7479e3d79e44", "31399ffe6db3f0da96f199d3feb7572a386d3560ed85a36f81ff9df196c29940"),
        // 1: native-combat-custody-timeout
        ["27e40f89eb6438925abe46f2b9ba00304dd2c6725f89fae1caa83129732a31d7/native-combat-custody-timeout"] = ("b3317d835e97035d0f029098c35ecf713e726800afd88b53ce465b8da414ef96", "fe6234c1ce27b0a382af7452595021eb527527d4194a4497dd1e66ebded95909"),
        // 1: native-combat-force-cancellation
        ["82f460c98f23aae7d995a2da09287f2e92ceb59cf5f01bc18c11536a7c14e3d8/native-combat-force-cancellation"] = ("12a8bc3eecf5a2f417547d979996e1897373df4b706d1ea07645caaca40d165a", "4f8748ae0462f75662ef6f8601428aa4280669ac212f510bf5a2efec6fe6be95"),
        // 1: native-combat-force-completion
        ["cf2b4ad8db752590f437b96cc4ee42719710578c5ac2044577941dc4b3e40272/native-combat-force-completion"] = ("076411167605d6b3cf45b222f99e8213f5137b30a0e759c6937bd06d186cba32", "1c875d02cee3c215c53704caf4ad096e57929126bc0d1cb717f40ab958d66e67"),
        // 1: native-combat-no-custody
        ["e21371d203fa54d501702a2d35aa6c83a409a7a05d960e1032e6c039be42c5bf/native-combat-no-custody"] = ("0a550924c04cd25c2f67d6d3fc508e7be6e3e7a5d2f9e4ce14a59ff319a45d56", "7f8d84a484e08b4402eae34e39cf1fe9403ceda48baadbb41691a567e5f17369"),
        // 1: native-combat-no-post-assault-retreat
        ["6aec3981e10395b144b0781e7f27d4591859cee484c4ce864344661a0c47b3a4/native-combat-no-post-assault-retreat"] = ("5de6d6692cb44feeac6b176b64e373a6a019d583c5dd5dd56b0274b6ec8ee04f", "a7c66129ba776ec07934d3d06c7c28ba974c5efd2fe7f4f5b92cbe1ecb8a10be"),
        // 1: native-combat-rba-cancellation
        ["44d02c4ba2238fe2fbe47e279f22b34c2a64292c9d26c569b32fddfe982c88d6/native-combat-rba-cancellation"] = ("3b7e2835c36d8f61ad239666a812d47506f7a5e50d48212e60db661412ff4ce7", "c0782827e12adbab899e8b0f67309b9b0099ea61eb3706ae6fcce1828ef38e56"),
        // 1: native-combat-retreat-timeout
        ["078c5e8abfa00f224ec39cea10eb38feaf56f627219095284d4a3a9cf41efca2/native-combat-retreat-timeout"] = ("da1d1461f3ea9caa302baff153804113a749fe4b384eb580b8f0c42a363ace78", "442ae8d24254a748789e843e3ce32be2dad93c48f603390ccdaf4ade222321e3"),
        // 1: native-combat-selection-timeout
        ["a1c719ac8b315017179c625f38e112365ea0fa331a721118e78c8f13db61de1d/native-combat-selection-timeout"] = ("dffc09c39aec1431958dfb7923fc1854d63fd6e11b674d61d97743834f23ef65", "c26a8cd24b1c83ce8ba50c4cfe9cac6a51a5abddac29c25e8ac87e79ee4685f0"),
        // 1: native-combat-successor
        ["6a2502d5ce35892b6b37e992ee10cf069cbaad599a8ef0b41cf067e30385e4d9/native-combat-successor"] = ("5d021e53e1b427c1907f5cc63c58814a4c99905a742256f2a8186ee01644de68", "8bbeefa0c3e092527c7cac036d676c894294a5113f640570eeb595946daf7f35"),
        // 1: native-combat-world-settlement
        ["bb22354fb11444475cbb6ee9cfc66beac8710cc31c7f2661957cb9ac4ce166f6/native-combat-world-settlement"] = ("9a376873d3c87ae121651a03ebb6ae9d8a7209b040dcf7501f75ecc8109553b3", "6ffcd31e58d4b33edd254fa5f55058890b34a68e26cd91facafc8ad47acdefb5"),
        // 1: native-cycle-control-timeout
        ["4133b24cf25be4c578baaf438c23e491f92a90b64e261b60591dbdc19fd50886/native-cycle-control-timeout"] = ("f9839fe7657e38aa443e29983cc139c651ea26ad43bb42c1ac3c9b5c87791c45", "76f726b91cf3e35ba7f0f9d14a88d7e7af8266b4f4656128c6eb3f9560f62f0f"),
        // 1: native-reserve-release-timeout
        ["3f43675fa755cb06fc51253d74a28f1358fe393e88b49d56b14a75bec12d51ac/native-reserve-release-timeout"] = ("d9e12a1cb28ce7639e8ead27e08dfccd313e305036d5198e743b9600ed4526e5", "b7f08af90e06df24fdc271cd91599a5df76ac4c4564707c6f3007d8ca652b333"),
        // 1: native-second-combat-no-attack
        ["bab5616636a2b1f475fcb2aafa8bef4149394dbaac54ff9b7e996b6a62b3679b/native-second-combat-no-attack"] = ("52c609a6da13893fc49e09411ce18be9cdfa9139e9a4fc04963279274f9fa5fe", "89587682d9d5f2380f4351c25ff6ae7908815494b7c9df7a1795a0d0f0c680ba"),
        // 2: native-combat-anti-armor
        ["b8abf77dc210fd72b1376e3e02f4ccb58411d5e40f38b8d6236c6cbaeeaa26f3/native-combat-anti-armor"] = ("5e0170d43f908437b55999c2675d5cdb59474b7ccef87f9ed7c124a12117b80f", "ed992a228a65e27667188ec5b2b2131e2b872f65e3fd099cd6e8be2cb1b22985"),
        // 2: native-combat-assault-result
        ["ef7949723aa5fc769ae5cf1fdf62e3d092b6d2aa4902f89171e207bc738906c5/native-combat-assault-result"] = ("231ea6b634be49afeb74ac7218ab215ca890c9c5199175c185267bfb99310f4a", "0a482f94aa245d2525c19bd34031f7bad22dc1b86418a2ea7baaf748b0537b6e"),
        // 2: native-combat-barrage
        ["addf9f828082b94d8928c01b6ce79c961d0d86a6706fcd1b6f1b54f767162407/native-combat-barrage"] = ("dbebc2f7f24502c40f81114ead847226e0342114682c177f346913426dce4084", "976b568f262c238ada4c1d2e9c124e4ffc3046444a129c6971bfe813e12c04a7"),
        // 2: native-combat-cancelled-assault
        ["31d69a88ca2cf22da9a015a0166f408975aa93e179a1425d1e6fb10c70024c7f/native-combat-cancelled-assault"] = ("fc33ee990cc1cdc6310a7397344c59990b3596bd5303174ad0985345bfe7a1fc", "1e99d3b966e427a36dd49d9cc2f179a24e5e5a3e4208c1004e0350b24c0aa9df"),
        // 2: native-combat-custody-timeout
        ["3b0cae8f0fc2b4ae86ea88a92c2c3a83a46380cbcfa42e8793900ce5548d32f1/native-combat-custody-timeout"] = ("ce181cb554e6e037863a4f648fec1f9428d13e505b2545b68e29237e1b30ddc6", "a367163ca1bc71cd6806b4ea832f6bf92fcfa9b279a29466d66dda2b5c43ce76"),
        // 2: native-combat-force-cancellation
        ["11ee0033d00f6f0bdf14a6026ec595ebf3a5b2189d4e294f1c1399cdd84af8bb/native-combat-force-cancellation"] = ("c680c874837162dc07cf021e0c4d85a7ee46261555ddfc5075542e715076a7fe", "7135b8ea604a638a20e4eda811f68a5660544bcba941d472c22acf2944ef5c3c"),
        // 2: native-combat-force-completion
        ["6046daa3df5a3a5cb4ad55b453c25f965546859f3c9612e95bbfe74305ab478f/native-combat-force-completion"] = ("20dca9ef2734494134ccf2b679e6fe4d957ee7adfcce91acab9d9387e77774a3", "475c6cf6911762750c39ad5bd8641cc59dc109cd5f3b5f6b5c685047ca376e33"),
        // 2: native-combat-no-attack
        ["c1d28952bd6ba799e647d1dcb2d35051ec39df599d332b07f3ade3ff6bdd16f6/native-combat-no-attack"] = ("1043d796bbea4e20f9985b1cab161ec5bc85d7cba71e7bcbd83565736830af54", "cec74d1a053cb8daade9d567906e462f0a96daf31a7705a4ad1be5136e9d45fa"),
        // 2: native-combat-no-custody
        ["f1eef28516e5581ebef30e10b646edbb5a56078fb028bd006b68b43e72f8c757/native-combat-no-custody"] = ("9a99a908a7f15680c2466c68b9f97508b6bd9f4aae3a3a2be49f7ea4afd2149d", "4b1d363b3130a88cc514b8da8f063753d7b28438f934a316ae2fcf281b8cb323"),
        // 2: native-combat-no-post-assault-retreat
        ["030facbd05c81b7690d14da1d40f6b4979591e78c7073c8f41db4d54f3798f61/native-combat-no-post-assault-retreat"] = ("b966513d12917e352996a20870e783372f6e3ae3ed855e4e4d37059d9b44aafb", "7de990bf036b05c52f206cf9cf40155a301eba70bf4b1acdc177104b8f31b4ad"),
        // 2: native-combat-rba-cancellation
        ["03d235eb596b35b8c623f85f5476a9590fb088124945e6a201f75447f9e9caf3/native-combat-rba-cancellation"] = ("6b759ee7eaeec03fe924ade3c96d15cf33ba41b4988b6a5dc4dc44c28065777c", "0eb38715bd930ec9c3a3b0553dfdfb643d2d7ffa6f4f89e308b3a435a546f3c3"),
        // 2: native-combat-retreat-timeout
        ["91aa2bd26b9da102fc7745352e1a0e0a95b894474e1916f61af403839306dbe5/native-combat-retreat-timeout"] = ("38c56b950b52300c3b844206388b015723297a60e8e131bbc98a7ddb3c7ff4a7", "629d20f6168bbf3e09ebb8e836004cca85a51ec2cc0c2f8654a7e6ecde11db26"),
        // 2: native-combat-selection-timeout
        ["5a63e8d1fbe3058f48d255bc0ebab87decb509fd77d600d2695df0fe2020f16d/native-combat-selection-timeout"] = ("7dfd53cc1342827082e3c402baf38d6dc81617e83e99711bcb488d1b86db31bc", "38b4df05f5f201e60aa31268c5b2b7dfd1a1db92504c92d8b0d0d6404f9d57ef"),
        // 2: native-combat-successor
        ["957d32d66a1a3381c18c24054b701a8511443d66e1c706918778c512894f4171/native-combat-successor"] = ("6febb076b8afc1b2f333077bd25e6e21dedbe8eed5596e7820037c8a6f74ed46", "9db576e6cb1d8e3fbb5b6ca7bf23b3ae57341a9617b59c4a2151faaa2237e55d"),
        // 2: native-combat-world-settlement
        ["91f38c9ff375cee9fb956e025318f616971c327b13e11bc9263dba862d94ce21/native-combat-world-settlement"] = ("bfed8c543a334be11b61421afa338e66fe0830314abf10cae8635dcc76ccb413", "bd9c3f4e81fd4ba8797970018d4ddddb271240d9f1fbe2588da5db423ac0b285"),
        // 2: native-cycle-control-timeout
        ["0e019cfef6a9770b68cc02b7a09218d6103b8b8dbfc2816f769f9f4e4da09a41/native-cycle-control-timeout"] = ("9ac3e0de512dc26bc4ea6f35d6fd5f94a58e03cb5b3c3118a2495e0150c1c8b1", "e0883477457bc0c131b6d6fa7f74d138b15da0f8bdd28c21f9c7af500e6048e6"),
        // 2: native-reserve-release-timeout
        ["acf48d22118841cd09723a7240fa6bb8def6a85a1b5592bbf3443ed9b4aadc24/native-reserve-release-timeout"] = ("54e2fc1b1fd3053010f339704302bdc0914cc84b0184156a0238ac26ef48df01", "59b37355fa4963835b68b3503c77804102880610f306be864aa75d3f9029fa1a"),
        // 3: native-combat-anti-armor
        ["6d45f3598b65e51b23e5264593667cb5458eaccecab19fc8c9a94c20b0fbeb4d/native-combat-anti-armor"] = ("67d0d2261ef04fed3e090ebbe7b4291cd9d81d44e205d81d2c1d414187b76bb6", "9aacec3d0b77bd6f2c094cc6a8299fd05924ecdf6d9a886b450f8da54d23a35e"),
        // 3: native-combat-assault-result
        ["8a0984d265913de8ca45b204e1d734d3a714b4b81c46aad7be013b109311e1cb/native-combat-assault-result"] = ("e1389f5308bbf4b1e48b66103379a6c1bd9dde214acbc6b4d9ac166d20ab20de", "54ba5052cb4e5ea66330b5521ee96197df14496cd4dc24ce6620f4b9378b6c40"),
        // 3: native-combat-barrage
        ["b6a667fd5dde00e5121e7901931517e6c3b4229166b55b03bc373aae2d775b28/native-combat-barrage"] = ("3ea7e82776a3bbb57c9a7ef455bb2bf9f9e6a89b4267430919f1ec6ffe1805d5", "4e54824e710ed28b4e5b69a9c4e63c91330899d543091b0194529a2f55cee354"),
        // 3: native-combat-cancelled-assault
        ["5815e30c74fbcc9c25d97fee18aad6284c99f44173f41f8c694f863020710707/native-combat-cancelled-assault"] = ("f26d0b11b4ef806531bafd5d879378ccbd67f265e218aeb9b63b75b9014df286", "bb3de143b620695667eb2e8b2d7d7c51f57fb2ac180f84a9dae8dbab25f0a435"),
        // 3: native-combat-custody-timeout
        ["14d4bf721351e55d4f86598c92b7908eb6f071963d7ac9d490a6960d03696dc9/native-combat-custody-timeout"] = ("8e6272eb1ae6a81653b97fdf19039b94a01e532952bf76564910a150c82f8a71", "334608a131b30f8b98a2d8f2ebfa3d100475fe951d89470c518b75c53028cec9"),
        // 3: native-combat-force-cancellation
        ["e82340808e10c106b529058d2c3cd7068387d924b19a07ccc11f5806125a3772/native-combat-force-cancellation"] = ("c5c04b8d892fdd7a7b1510706be747714122f53429d90a22e8b5305824d27793", "529b2061cb0394d882bd6e33fe63c327447b0db39ad9d1c4f88f9c490882bdf7"),
        // 3: native-combat-force-completion
        ["17d860611e7655be68ad2aec591749ae12f45b934599b0607deceeba6a870f0e/native-combat-force-completion"] = ("0a7888175196b8c884d4df2355254d653fa57b760ccccfb2cbd75be1f32665f1", "925acec06a59185cd39b2ecd201f0e3fd933f00bd09746ff2f98f3b2d5ad7742"),
        // 3: native-combat-no-custody
        ["294bcb80109506e43260bd140d03e5e3129654c6d413c92442fd70067bf7367d/native-combat-no-custody"] = ("901b8fb9700ed60bbccbe804e980b5d33a583a7b63c69e54ddeddd938781b0cb", "77b78c462f43595cf2c2a0561b9773cf5dc54b197237d497b16503081a0afce9"),
        // 3: native-combat-no-post-assault-retreat
        ["8f8b6f645a7b6aeb7fff45e15b3c8c66ce3d4edc7b5885d51f6bb0d188ab74b6/native-combat-no-post-assault-retreat"] = ("5a2a4a8d50653dcb5259eb641561c0263e6e57010682aff7cc37e108a6e39e0d", "0073be88ae8b1525105102c81dccf522c1a9976d780db8a2bf42c5b2d173231b"),
        // 3: native-combat-rba-cancellation
        ["1f9ebc4a450b4ee64be4317054565278b7fb8f5caa780f94e3d5c3d6f215ce31/native-combat-rba-cancellation"] = ("033457c2c8d6b71e10fdb1f1e597de468089650be334da1249d92b496f94580b", "3f23d81dab7fb357bc286ca638395c526a42780abb409cb70fd565e1431c4e54"),
        // 3: native-combat-retreat-timeout
        ["f8b9ab950df5637f7a4ebe2f5c2f07e44bf026387882ff53ba4201a7ea779556/native-combat-retreat-timeout"] = ("10b9fdd77d9bcb0ae7af167a59791ae3b4d202b883083cfe74e0b70f4b5f3709", "32b26c713155bd3459d57a6af907e8b014d5f068d22da2c36d0babcb853f95cc"),
        // 3: native-combat-selection-timeout
        ["39124e21cc4de21164c592a69bcc875fc2cd3e9ff9876856593b6c2f1b05fe57/native-combat-selection-timeout"] = ("c7fc2072b633773fc14d535882f8a7c881808025b0338952ae2cb662e4e63660", "def8c90a39ae0162e78d62b82814c1511e51f55bde5d403bf390850ef94c4f28"),
        // 3: native-combat-successor
        ["6d10bbc54f3607936295953c28e09426e379ec5082fa6d4398bc0de828a7dd38/native-combat-successor"] = ("05084a246698887ba33ed60c6a24e2da0be20c4d7a359090c0db15c9d4c56c13", "ddad1fb42d53e525dbac049a4f99988fe2b485c15dc93daa1b4b273e2af4ceb9"),
        // 3: native-combat-world-settlement
        ["d0499c8f284e83f1531a8a43862abba91c1b38ffa1a9cd22034917d0442a66fc/native-combat-world-settlement"] = ("4be93e23e63aeee5376f1cc31035c7e0c88fd8155d74dba653ce5dfdab8cbfc4", "c2eb6af4e63b6cc13ea9eb23b0bdf3e072f584c8a563fe32850716945d247aee"),
        // 3: native-cycle-control-timeout
        ["4e046ae3a9f5a550a61ea8cd6e2d8349ab2a889692a43df0be7281bc96bac9d5/native-cycle-control-timeout"] = ("18179b520d9e8c63ecb6efaa41dd3bfb71cbdfae603a2e5a4a6b36aeab1befe3", "a65c26e0ae14ec268890d36d1ded6ff9b91e2619c2908291a5504d3086f94d3c"),
        // 3: native-reserve-release-timeout
        ["2b01769bd82800662d3a2bb4b966fe46645dc3b62633a9fff322fa88201015e5/native-reserve-release-timeout"] = ("63ae7ba3ab71c7a5dd48f392fccf6c4c3a8dc5751aa13bcd2ae84ef1337f1628", "9aa5637fd701da8a671b47415916405f9e05ae51defdefa57e6c02c82f22d169"),
        // 3: native-second-combat-no-attack
        ["4f134cb146bf28f711f5d3170e08f2e1134e15de9d74fee7f7d37de37a0d6440/native-second-combat-no-attack"] = ("9db7d7b3ad6ce242e146789746ed984ad73a95d1c83d37fc15e7d97907fb31ed", "b2dcce126385f33a70c20d5a538a28eb7d7ed2d2938df6f240ff79cd6106b9cd"),
        // 4: native-combat-anti-armor
        ["b9d75ed86e3c600506bdcfc12ea880b1772cb75dd2c4ee874b8a1d1c71ece53a/native-combat-anti-armor"] = ("8acfeac3ee5418a79a2f2e08c23c32b065d35064c1556c2583d314652ce00a8d", "ae64b26fb447aa9432f330cd3195b976fe92cc27f4958682ea73851fcc4701e0"),
        // 4: native-combat-assault-result
        ["ce4e19969d5ab917b0e23b727898ebdc3bda1e3e24b1a758c7efafb588ce43d3/native-combat-assault-result"] = ("7fc2b81a7deb54409480ce24c34dc0b48dd003c9b87fb984f98a6f38fa3f1ac3", "86dad50c34307e9968a18dfec259a7b5ef2e932ddb1797959055b51f57bd7f66"),
        // 4: native-combat-barrage
        ["a1293a5323cb00278645d98af79d2d91aa437fdab1f7a7bd664547bcce7d9306/native-combat-barrage"] = ("8b7c93bd497d696402ceb9f156e0c05d4de9b0b19536e2c93bc85ed2dc4c8371", "d613bc177282404d54c109e9f95f1177d2c5a94d6df963b2aa02319ba4330460"),
        // 4: native-combat-cancelled-assault
        ["89b6c201b78362d226702fdbcc44282ec041d5d75cf772ec018da6f13d79af8c/native-combat-cancelled-assault"] = ("e62d9fc3af4341a024b7a9b8228ce078319ad027e2e09c28a2f78267f2bd1bec", "49adec172d99ff1a42c534bfa08ce1d0a3ddbb8f6f570a019102cdde09563854"),
        // 4: native-combat-custody-timeout
        ["0de3f26eca60f16635f7a59414b4cd9bbc88b8fc39499b6acbcba6a988f3e744/native-combat-custody-timeout"] = ("4eecef6f42408a0c4ebd78c70230b5b571318ac64f7b91ef973635add9d0bcfb", "73d50d6ac0df4d53496b365fd619999debf0983f9b12e5b09089f09170907f5b"),
        // 4: native-combat-force-cancellation
        ["9de8f1ffc68bd6896447f94f0027df3d38795d2c24519658f7912dd2f7351c3b/native-combat-force-cancellation"] = ("f918b359fa9118eb39e2e8bcac68a1503473ca78cfb3d599b15d5181555c1cb6", "240f8a2f66d7628b5ff427b1ae24aef24b910c004c6c3399a32f31bb8b79b396"),
        // 4: native-combat-force-completion
        ["ade37cae7de6df2f2c6a401e2df5f2ff76e6f982893498d0d9e4ebfec7b8b16c/native-combat-force-completion"] = ("da250f9214ebb0aa579753dcb36d1a1704695761b3d1bc46b6f57ff1b920115c", "fedb579f78f4cc874e756181934e03e5d762fe9d99404963b5356db0c0d85c5d"),
        // 4: native-combat-no-attack
        ["83f35cbc2fa3888528e9e2400c9135b4a0679c7e3f5a584e4ea33a19eb53134e/native-combat-no-attack"] = ("261c87a818126d6d7abb290e881d271421b8fa2c1585d4a993b92173de120bae", "5ca971fcac1dd91c0af0726a88123af1f7cb9ff2068d67c2ab5093e3dc0cb09a"),
        // 4: native-combat-no-custody
        ["3fee30a76d692133600d0641719ef62b3c48d4e19076ad1f47315e80a0ad1678/native-combat-no-custody"] = ("7463cbeb765a63b5265b87a933fd4887707fd56b62714ed480009693cd38b6b5", "7e5b746e4706c2265b559af219ccd09b056bac99f29a642b350986a99ac75be7"),
        // 4: native-combat-no-post-assault-retreat
        ["eab85fa51fb561725ac4aa13cd570cbedb7fb228376b624c6c0a86190d5e2939/native-combat-no-post-assault-retreat"] = ("9eecd5066e8948604a1d16d88b5db97abf403ffc520c5d84dd4da693fc2b3dd4", "4cff8bc5249bf99700e2092684133e5af161cc7ba3806a70e61864c88782cdcd"),
        // 4: native-combat-rba-cancellation
        ["9113ac0112921a7b065cb35e397d6f088c6f25a4b78ad6eb49ed4c7bad90ccac/native-combat-rba-cancellation"] = ("453e2d266900597467f90f7cbd6736ee87c5ef52a7c481d63b6c5fe002e94e8d", "fcb62ea3c28fe99799e2d6685e642c315d39164ec524db4c9750be8abad5aa9f"),
        // 4: native-combat-retreat-timeout
        ["1462896edb2c3a5c45d56aa958d3566ef82bca0f6b810a35f5f90af41fc07a75/native-combat-retreat-timeout"] = ("e710ff9ea9fc9ac45be5aa97fcff877f091be7ef090359f5d46685bc93241403", "3d13e1781dc825360bf57ddd68b96392a8bb3bb2b4a87e89112940b567e0ebdd"),
        // 4: native-combat-selection-timeout
        ["5c2f0e7e6ef877642dcc90f79305d3050ac06260a1903e24d803963856ab0fee/native-combat-selection-timeout"] = ("fd506744b0d1ed82ab9974a8289ba944084750eb0d8534e96c163e7180e4a79f", "581c7ca3d9ba6c50829aab0c5dc5b33370521f3785b7582f5a371ed9b00601f7"),
        // 4: native-combat-successor
        ["3c24fb92add1e18d04c04dd8f91d874999c66b1e7304b593a78772b83c263c13/native-combat-successor"] = ("354a692e5e230a8224bf865eac855497218b87f69284ca7eaf9f36ef6ad62dc8", "1c8f928e5a59fc90f9ddb282b4e7bef3256b39439f57caa508d971a073ea646a"),
        // 4: native-combat-world-settlement
        ["c4fe37f7a31e28d00503e7f698919d9cf24b899faec6f2a1e916762aeec107df/native-combat-world-settlement"] = ("4e6e642ea0a86e5bcd42e018da8f0c9287a63b38d50471bcfd529289bd9dc385", "8b90195abb459183b2bf6507e3725233b12d0ab544d2804ea556c36bdd19c161"),
        // 4: native-cycle-control-timeout
        ["409639b78cd03f0170da7ce72e5071f1a41262fca288c55823ff6993770ec5c8/native-cycle-control-timeout"] = ("970ae697efdb2b9ed7074c2fb494a942d05b58eae6d117eb48070baddd9136d3", "36aaef01a7a1bb99bf639920ddc922f20a17dd01a2514ef74f100b8ea6f9001f"),
        // 4: native-reserve-release-timeout
        ["e7fafd225c03f20d1ab314a84cab0785c165f9a7ef400c4f8de21f8137cf0088/native-reserve-release-timeout"] = ("6076098352c55fc29a4a63c0a0cbff8ec1bc819ad242749097b38c96854b50e7", "c9cd5ef1d4d3ea57d398c17a093657bd899ee5608c2bc821f82b24a85c9830cf"),
        // 5: native-combat-anti-armor
        ["9de7f34945e7ad7fc69fb7722cd3c4c04cdc61c12ae23315c23ac755f137a754/native-combat-anti-armor"] = ("9039902dd4f095b78964790e91fe9526c1484159d40008d3ffd06a846b983655", "836f48af6226f493f320897509753873225a43921bd21a738bd829355eebff2c"),
        // 5: native-combat-assault-result
        ["2fbff9ac468b4139ab3a3bf91af7d6348c0ba43280b451cbdcafc7ec162a48d4/native-combat-assault-result"] = ("7871c26c1e401c460312e010b9b41fc58f440f8098c5fd5687f36896cd0a8cc5", "6852c8de2966ade54fb54c0a0d46b943a50bcd9bec37a1e0feb965aceeeec403"),
        // 5: native-combat-barrage
        ["902696ced77f939ba2c93ef40c8edbc8eb71e8b17e36ce2730811c8360b26f54/native-combat-barrage"] = ("b5f8da86fd969d62289fc5e14919eadede548f2290558b0659716494790160f2", "be850e54f7a56347faa10d7485f4b0d3cd118310455f353503f3f338d6f8ae3e"),
        // 5: native-combat-cancelled-assault
        ["f223f998206ca64835eb9a209f7c9ab4b34b61d42d7120df053185c6a20eb1de/native-combat-cancelled-assault"] = ("afb80f57ced178bf7fc8b0615ef058fe3d12cf0fb12366eda47ae88089f64154", "3186b7cef6bf79f5b537f570aec39fb77bbaf18eb91734523a5069e09cac44a2"),
        // 5: native-combat-custody-timeout
        ["9815241eea511287e7445fda58d4ecf5ce0082c50e834a1747491f21ffd00de5/native-combat-custody-timeout"] = ("295bb74602b2e55178057fcc78a2984a06eb14d7bdf8369627b81f02e5b5b1df", "e9f9fae0090262cf8d3d356f7095ea9e8d2c4d38fd8ecf72bc55661bbef633fc"),
        // 5: native-combat-force-cancellation
        ["9a4d684cb8b285252ad513683e9fdafbf6c0457ad2ac753d6983459b462a6a25/native-combat-force-cancellation"] = ("6e32d8bf2fb7e35dcd6bb4df9bbec4595815b95ed11d68c76e9c91a5a18c97c9", "da442ceee6f9e385360ceeb576408d147acce478cbdd6154d890f8f60fc7766e"),
        // 5: native-combat-force-completion
        ["5f71e5ae22d877ad81fdeae236f2355591cba4aa8a3d3580ed08f509a49f5d53/native-combat-force-completion"] = ("779f8cf2e755f11df4b124e0d659769f1debdc2f4c67bb2e50833752dc5a9991", "28d04c4d8951b38ed90c5ee00c4e9531032ce86e5a63dfa6c1f756a711a83d4e"),
        // 5: native-combat-no-custody
        ["c44d372828cca6e000cb9731ed732714e511f67ad8e2f719b1950d08c48858e3/native-combat-no-custody"] = ("5f5466a5881e631d02775ad744fa7659857e607e77a2898b46e711b5b701bb5f", "ea0a997405053c14deb3da4c6e41446b14bd968db25218aaeb49b49b1cdced51"),
        // 5: native-combat-no-post-assault-retreat
        ["894e8554b63fcfb9464fbbb21c7482c9a7499cb21f2561426bf5334b06c4a7e3/native-combat-no-post-assault-retreat"] = ("e45d003e2b1cde9f9d774d4b990d45d5e04e4e883b4daaa7e890cc250e73ceb3", "a3ca05a2fe715e20b0d7192e7132ddaa31aabb05306877e8bae9e96b489a30d2"),
        // 5: native-combat-rba-cancellation
        ["242fe46d7c145740fe655753ce5feb97d620447aa07ce7ac292d9f09d7c544e5/native-combat-rba-cancellation"] = ("634a79f9dcb2e7df62540904083ce847898ea3ac520e09507699c34f424849fa", "6cfe339afcd8ffcba57dbf525d6f3bd0a209a52a4b0b0f7da5f3a2ccd2b8bddc"),
        // 5: native-combat-retreat-timeout
        ["fb566fa8ba94ad87138a6f79559823fcc87e86b4f09d5ac6f536c069002242b3/native-combat-retreat-timeout"] = ("b616d84c63ebf0ff3afd27a7641341f2f1a72ae12ea8db804792e8225fb02bdb", "539044946f8e9a6416eee6d28a238c24deb335e187dae0cf973e03674bbb0e94"),
        // 5: native-combat-selection-timeout
        ["33977663ffe07222f64487e3d17381e8752e9a21a79c028fc83e8a7d8577587e/native-combat-selection-timeout"] = ("aeab6a4564b4707d184eae4028972830970e119b6765c989183dec36a2160056", "36dde6190115079c1a33aa08ccc483d09a69b98c113d975a62cbad56b4cf269c"),
        // 5: native-combat-successor
        ["a3cabc1b087502a52b2f4cfb46e6cfc2eb9beb09f7c496c6239dac4997b35d77/native-combat-successor"] = ("c1b9a6d79918e74d49246a63e320e41afe5dcb605bce104919f133d2d5e0daac", "e773d2d55709bfcc6efd71ff4831920348a863ee7fde913e8cca67cf29d6be3f"),
        // 5: native-combat-world-settlement
        ["43d1643eb70867b325595c541b3d123deb88cd4342dab4df4b1bf1253fafca8e/native-combat-world-settlement"] = ("cc0d54c6cb42fe8d7d630c3e0d583baac830aeb1b24707f71b7c54e9d1a9f65e", "2508efddd527a52f4a9b325d9c42afb8852a0a7eec8de228bcffbedf5a9d6a05"),
        // 5: native-cycle-control-timeout
        ["641d53040dedf8d90fc49c315798781d396189cecfd5213bc4fadcbf4e75e105/native-cycle-control-timeout"] = ("77b79f5596e4d7ad88107cfc08c60ed27c89e54eb19db8132eb4add4a1cde1b3", "b1ac7290ad8579089ae1b1ab4aa228b8087b3a9901cad3aa3e464c401ae19174"),
        // 5: native-reserve-release-timeout
        ["7b986268b8727c658f702d5b9eaa6aef4c0a146f4354632b5a985451b170fa2a/native-reserve-release-timeout"] = ("7e73f5a2f3809b711b7817f8972e4004944f1b0af3dfa134e77b72bbd9b5440f", "3730ebedc928decaa7bcc3f6eab730d33b52cc6c37c52c9cbb144dee6649f161"),
        // 5: native-second-combat-no-attack
        ["a2a9d960e71ad7cc061052163880d831b687d4a8eff4af64c9f81379e247f755/native-second-combat-no-attack"] = ("9361c3207105787caa1effe9bedda2597b098a239bec34a8c5ecc730ea2625ce", "7afd7864105ce85226a276bdfac79b82b5acf616343dd49a096a6f032be2e29d"),
    };

    internal static void AssertHistory(string address)
    {
        var parts = address.Split('/');
        var identity = $"{parts[0]}/{parts[1]}/{parts[2]}/{parts[4]}";
        if (Histories.TryGetValue(identity, out var expected))
            Assert.Equal(expected, Hash(address));
    }

    internal static void AssertCommand(string? address, string kind, byte[]? command, ExerciseStepEvidence? evidence)
    {
        if (address is null || !Commands.TryGetValue($"{Hash(address)}/{kind}", out var expected)) return;
        Assert.NotNull(command);
        Assert.NotNull(evidence);
        Assert.Equal(expected.Command, Convert.ToHexStringLower(SHA256.HashData(command)));
        Assert.Equal(expected.Receipt, Convert.ToHexStringLower(SHA256.HashData(CampaignActionAcceptanceReceiptSerializer.Serialize(evidence.Receipt))));
        S7cPrefixCapture.Write("role-golden-hit", $"{address}/{kind}", new { expected.Command, expected.Receipt });
    }

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
