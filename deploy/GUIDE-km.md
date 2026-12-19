# ការណែនាំដាក់ BLIS លើ Server (VPS)

ការណែនាំនេះនឹងជួយអ្នកដាក់ប្រព័ន្ធ BLIS ឲ្យដំណើរការលើអ៊ីនធឺណិត ដើម្បីឲ្យគ្រូ និង Admin ចូលប្រើបានពីគ្រប់ទីកន្លែង តាមកុំព្យូទ័រ ឬទូរស័ព្ទ។ ចំណាយពេលប្រហែល **៣០ នាទី**។ អ្នកមិនចាំបាច់ចេះកូដទេ គ្រាន់តែ Copy ហើយ Paste ប៉ុណ្ណោះ។

## អ្វីដែលត្រូវរៀបចំ

- កាត Visa/Mastercard ឬគណនី **PayPal** (សម្រាប់បង់ប្រាក់ Server)
- អ៊ីមែលមួយ
- ចំណាយ៖ **$6/ខែ** (Server) + ជាជម្រើស $1.20/ខែ (Backup ស្វ័យប្រវត្តិរបស់ DigitalOcean) + ជាជម្រើស ~$10/ឆ្នាំ (ឈ្មោះ Domain)

## ជំហានទី ១៖ បង្កើតគណនី DigitalOcean

1. ចូលទៅ <https://www.digitalocean.com> ហើយចុច **Sign up**
2. ចុះឈ្មោះដោយអ៊ីមែល ឬ Google
3. បញ្ចូលកាត ឬ PayPal ដើម្បីផ្ទៀងផ្ទាត់គណនី

## ជំហានទី ២៖ បង្កើត Server (Droplet)

1. ចុច **Create** (ប៊ូតុងពណ៌បៃតងខាងលើ) រួចជ្រើស **Droplets**
2. **Region**៖ ជ្រើស **Singapore** (ជិតកម្ពុជាជាងគេ ដំណើរការលឿន)
3. **Image**៖ ជ្រើស **Ubuntu 24.04 (LTS) x64**
4. **Size**៖ ជ្រើស **Basic** → **Regular** → **$6/mo** (1 GB RAM / 25 GB)។ គ្រប់គ្រាន់សម្រាប់សិស្ស ៣០០ នាក់
5. **Authentication**៖ ជ្រើស **Password** ហើយដាក់ពាក្យសម្ងាត់រឹងមាំមួយ (យ៉ាងតិច ១២ តួ)។ **សរសេរទុកឲ្យល្អ** កុំផ្ញើក្នុង Chat
6. (ណែនាំ) គូស **Enable automated backups** (+$1.20/ខែ) ដើម្បីទុកច្បាប់ចម្លងទាំងមូលរៀងរាល់សប្តាហ៍
7. **Hostname**៖ វាយ `blis`
8. ចុច **Create Droplet** ហើយរង់ចាំ ១ នាទី
9. ចម្លងលេខ **IP Address** (ឧ. `152.42.xxx.xxx`) ទុក

## ជំហានទី ៣៖ ដំឡើង BLIS (Copy ១ បន្ទាត់)

1. នៅលើទំព័រ Droplet ចុច **Console** (ខាងស្ដាំខាងលើ)។ ផ្ទាំងខ្មៅមួយនឹងបើក (នេះគឺ Server របស់អ្នក)
2. Copy បន្ទាត់ខាងក្រោម រួច Paste ចូលផ្ទាំងខ្មៅ (ចុចកណ្ដុរស្ដាំ → Paste ឬ `Ctrl+Shift+V`) ហើយចុច **Enter**៖

   ```
   curl -fsSL https://raw.githubusercontent.com/veasnatoenkh/BLIS/main/deploy/install.sh | bash
   ```

3. វានឹងសួរ **Domain**៖
   - បើមិនទាន់មាន Domain ទេ **គ្រាន់តែចុច Enter**។ វានឹងប្រើអាសយដ្ឋានឥតគិតថ្លៃដូចជា `152-42-xxx-xxx.sslip.io` ដែលមាន HTTPS (សោរ 🔒) ស្រាប់
   - បើមាន Domain ហើយ សូមមើលជំហានទី ៦ ជាមុនសិន
4. រង់ចាំ **៥ ទៅ ១០ នាទី**។ នៅចុងបញ្ចប់ វានឹងបង្ហាញ៖

   ```
   BLIS is running!
   Open:      https://152-42-xxx-xxx.sslip.io
   Username:  admin
   Password:  xxxxxxxxxxxxxx
   ```

5. **សរសេរពាក្យសម្ងាត់នោះទុក** (បង្កើតដោយចៃដន្យសម្រាប់តែអ្នក)

## ជំហានទី ៤៖ ចូលប្រើលើកដំបូង

1. បើកអាសយដ្ឋាន `https://...` នោះក្នុង Chrome (កុំព្យូទ័រ ឬទូរស័ព្ទ)
2. ចូលដោយ `admin` និងពាក្យសម្ងាត់ពីជំហានទី ៣
3. ចូល **Profile** (ប្រវត្តិរូប) ហើយ **ប្ដូរពាក្យសម្ងាត់** ជាថ្មីភ្លាម
4. ចូល **Settings** (ការកំណត់) ដាក់ឈ្មោះសាលា Logo និង Telegram
5. ចូល **Users** (អ្នកប្រើប្រាស់) បង្កើតគណនីឲ្យគ្រូម្នាក់ៗ
6. ផ្ញើអាសយដ្ឋានទៅគ្រូ។ BLIS អាចដំឡើងជាកម្មវិធី (App) បាន៖ នៅលើទូរស័ព្ទ Android/កុំព្យូទ័រ ចុចប៊ូតុង **Install / ដំឡើង** ឬ ⋮ → **Install app**។ នៅលើ iPhone ចុច Share → **Add to Home Screen**
7. ទំព័រ **ចុះឈ្មោះតាមអនឡាញ** សម្រាប់អាណាព្យាបាល គឺ `https://អាសយដ្ឋានរបស់អ្នក/apply` (មិនចាំបាច់ Login)។ អាចដាក់ក្នុង Facebook Page ឬបង្កើតជា QR បាន

## ជំហានទី ៥៖ Backup (ការពារទិន្នន័យ)

ប្រព័ន្ធរក្សាទុកទិន្នន័យដោយស្វ័យប្រវត្តិ ៣ ស្រទាប់៖

| Backup | ពេលណា | កន្លែង |
|---|---|---|
| Database របស់ BLIS | រៀងរាល់ថ្ងៃ (ម៉ោងកំណត់ក្នុង Settings) | ទាញយកបានពីទំព័រ **Settings → Backup** |
| Database + រូបថតទាំងអស់ | រៀងរាល់យប់ ម៉ោង ២:០០ | `/root/blis-backups` លើ Server |
| Server ទាំងមូល | រៀងរាល់សប្តាហ៍ (បើគូសក្នុងជំហាន ២) | DigitalOcean |

**ណែនាំ៖** ម្ដងក្នុងមួយខែ ចូល Settings → Backup ហើយទាញយកឯកសារចុងក្រោយទុកក្នុងកុំព្យូទ័រ ឬ Google Drive។

## ជំហានទី ៦ (ជាជម្រើស)៖ ប្រើ Domain ផ្ទាល់ខ្លួន (ឧ. blis-school.com)

1. ទិញ Domain នៅ Namecheap, Cloudflare ឬ GoDaddy (~$10/ឆ្នាំ)
2. ក្នុង DNS របស់ Domain បន្ថែម Record ប្រភេទ **A**៖ Host = `@` (ឬ `school`), Value = **IP របស់ Server**
3. រង់ចាំ ១០–៣០ នាទី
4. បើកផ្ទាំង **Console** ម្ដងទៀត ហើយ Paste (ប្ដូរ `blis-school.com` ជា Domain របស់អ្នក)៖

   ```
   cd /opt/blis/deploy && sed -i 's/^DOMAIN=.*/DOMAIN=blis-school.com/' .env && docker compose up -d
   ```

5. បើក `https://blis-school.com`។ ទិន្នន័យទាំងអស់នៅដដែល
6. បើប្រើ Google Drive សូមប្ដូរ **Redirect URI** ក្នុង Google Cloud ជា `https://blis-school.com/google/callback` ហើយភ្ជាប់ Drive ម្ដងទៀតក្នុង Settings

## Update កម្មវិធីទៅកំណែថ្មី

ពេលមានការកែប្រែថ្មីលើ GitHub បើក Console ហើយ Paste៖

```
/opt/blis/deploy/update.sh
```

វាធ្វើ Backup មុន រួចទាញកូដថ្មី ហើយចាប់ផ្ដើមឡើងវិញ (ប្រហែល ៥ នាទី)។ ទិន្នន័យមិនបាត់ទេ។

## បន្ថែមសាខាថ្មី (ទិន្នន័យដាច់ដោយឡែកទាំងស្រុង)

សាខានីមួយៗមាន BLIS ផ្ទាល់ខ្លួន៖ Database, សិស្ស, ចំណូល/ចំណាយ, គណនី admin, Telegram និង Settings ដាច់ដោយឡែក។ សាខាទី ១ មើលមិនឃើញសាខាទី ២ ហើយសាខាទី ២ មើលមិនឃើញសាខាទី ១ ទេ។ ប្រើ Server តែមួយ (មិនចំណាយបន្ថែម)។

1. បើក Console ហើយ Paste ម្ដងមួយបន្ទាត់៖

   ```
   /opt/blis/deploy/update.sh
   ```
   ```
   /opt/blis/deploy/add-branch.sh branch2
   ```

   (`branch2` ជាឈ្មោះខ្លីរបស់សាខា ជាអក្សរឡាតាំងតូច គ្មានដកឃ្លា។ អាចប្ដូរបាន ឧ. `takhmao`)
2. ពេលវាសួរ **Domain:** ចុច **Enter** (ប្រើអាសយដ្ឋានស្វ័យប្រវត្តិ ឧ. `branch2.188-166-186-57.sslip.io`)
3. ចប់ វាបង្ហាញ **អាសយដ្ឋាន, Username, Password** ថ្មីរបស់សាខា។ សរសេរទុក ហើយផ្ដល់ឱ្យអ្នកគ្រប់គ្រងសាខានោះ
4. អ្នកគ្រប់គ្រងសាខា Login → ប្ដូរពាក្យសម្ងាត់ក្នុង Profile → ដាក់ឈ្មោះសាខា, អាសយដ្ឋាន, លេខទូរស័ព្ទ និង Telegram ក្នុង **Settings**

ចំណាំ៖
- `update.sh` Update ទាំងសាលាធំ និងគ្រប់សាខាក្នុងពេលតែមួយ
- Backup រៀងរាល់យប់ធ្វើទាំងអស់៖ `blis_...tar.gz` (សាលាធំ) និង `blis-branch2_...tar.gz` (សាខា)
- ភ្លេចពាក្យសម្ងាត់ដំបូងរបស់សាខា៖ `cat /opt/blis/deploy/branches/branch2.env`
- យក Backup សាខាមកវិញ៖ `/opt/blis/deploy/restore.sh /root/blis-backups/blis-branch2_ឈ្មោះឯកសារ.tar.gz branch2`
- មើលកំហុសរបស់សាខា៖ `docker logs --tail 100 blis-branch2`

## ពេលមានបញ្ហា

| បញ្ហា | ដំណោះស្រាយ |
|---|---|
| បើកទំព័រមិនឡើង ក្រោយដំឡើងភ្លាម | រង់ចាំ ២ នាទី (កំពុងយកវិញ្ញាបនបត្រ HTTPS) រួច Refresh |
| ភ្លេចពាក្យសម្ងាត់ admin ដំបូង | Paste `cat /opt/blis/deploy/.env` ក្នុង Console (ប្រើបានតែមុនពេលប្ដូរ) |
| ចង់ឃើញកំហុស | Paste `cd /opt/blis/deploy && docker compose logs --tail 100 blis` ហើយ Copy លទ្ធផលផ្ញើមកខ្ញុំ (កុំផ្ញើពាក្យសម្ងាត់) |
| Restart កម្មវិធី | Paste `cd /opt/blis/deploy && docker compose restart` |
| យក Backup មកវិញ | Paste `/opt/blis/deploy/restore.sh /root/blis-backups/ឈ្មោះឯកសារ.tar.gz` |

## សុវត្ថិភាព

- កុំចែករំលែកពាក្យសម្ងាត់ Server (root) ឬ admin ក្នុង Chat ឬ Telegram
- Repository នៅលើ GitHub ជា Public ប៉ុន្តែពាក្យសម្ងាត់ទាំងអស់ត្រូវរក្សាទុកតែលើ Server (`/opt/blis/deploy/.env`) មិនមែនក្នុង GitHub ទេ
- Firewall បើកតែ SSH, HTTP និង HTTPS ប៉ុណ្ណោះ
